from pathlib import Path
import sys, json, wave, math, shutil, subprocess, hashlib, html
import argparse
ap=argparse.ArgumentParser()
ap.add_argument('--workspace',required=True,type=Path)
ap.add_argument('--output',required=True,type=Path)
args=ap.parse_args()
W=args.workspace
sys.path.insert(0,str(W/'audio-libs'))
import numpy as np
from scipy.signal import butter,sosfilt,resample_poly
from scipy.io import wavfile
import imageio_ffmpeg
from piper import PiperVoice,SynthesisConfig
ROOT=Path(__file__).resolve().parents[2]
OUT=args.output;OUT.mkdir(parents=True,exist_ok=True)
RAW=ROOT/'SourceAudio/Review_v01';RAW.mkdir(parents=True,exist_ok=True)
RATE=44100;rng=np.random.default_rng(791)
records=[];sounds={};groups=[]
def time(d): return np.arange(round(d*RATE))/RATE
def tone(f,t): return np.sin(2*np.pi*np.cumsum(np.broadcast_to(f,t.shape))/RATE)
def filt(x,low=None,high=None):
    band=[low,high] if low and high else (low or high)
    return sosfilt(butter(3,band,btype='bandpass' if low and high else 'highpass' if low else 'lowpass',fs=RATE,output='sos'),x,axis=0)
def noise(n,low=50,high=4000): return filt(rng.normal(0,1,n),low,high)
def fade(x,a=.02,b=.12):
    x=x.copy();n=min(len(x),int(a*RATE));m=min(len(x),int(b*RATE))
    shape=(-1,)+(1,)*(x.ndim-1)
    if n:x[:n]*=np.linspace(0,1,n).reshape(shape)
    if m:x[-m:]*=np.linspace(1,0,m).reshape(shape)
    return x
def reverb(x,amount=.2):
    y=x.copy()
    for delay,gain in [(0.073,.6),(.127,.43),(.211,.27),(.347,.16)]:
        k=int(delay*RATE)
        if k<len(x):y[k:]+=x[:-k]*(amount*gain)
    return y
def stereo(x,spread=.13):
    if x.ndim==2:return x
    delay=int(.011*RATE);right=np.concatenate([np.zeros(delay),x[:-delay]])
    return np.stack([x*(1-spread)+right*spread,right*spread+x*(1-spread)],axis=1)
def write(id,title,x,category,loop=False,source='procedural',peak=.62):
    x=np.asarray(x);x=x-np.mean(x,axis=0);mx=np.max(np.abs(x));x=x*(peak/max(mx,1e-6))
    x=fade(x,.04 if loop else .004,.12 if loop else .035)
    assert np.isfinite(x).all() and np.max(np.abs(x))<1
    wav=RAW/(id+'.wav');wavfile.write(wav,RATE,np.int16(x*32767));sounds[id]=x
    records.append(dict(id=id,title=title,category=category,seconds=round(len(x)/RATE,3),loop=loop,source=source,peak_db=round(20*math.log10(np.max(np.abs(x))),2),wav=wav.name,sha256=hashlib.sha256(wav.read_bytes()).hexdigest()))
def ambience(kind,d=24):
    t=time(d);n=len(t)
    if kind=='ocean':
        surge=(.45+.28*np.sin(2*np.pi*t/6.1)+.13*np.sin(2*np.pi*t/9.7))**2
        x=noise(n,90,4200)*surge+noise(n,30,160)*.35
        x=stereo(x,.4)
    elif kind=='depth':
        x=.12*noise(n,28,280)+.024*tone(43+.4*np.sin(t*.3),t)+.018*tone(68+.7*np.sin(t*.21),t)
        for start in [5,16]:
            a=np.maximum(t-start,0);env=np.where((t>start)&(a<3),np.sin(np.minimum(a/3,1)*np.pi)**2,0)
            x+=tone(310-12*a+4*np.sin(t*2),t)*env*.011
        x=stereo(reverb(x,.4),.35)
    elif kind=='engine':
        x=(tone(57.5,t)*.12+tone(115,t)*.05+tone(172.5,t)*.025)*(1+.05*np.sin(t*11))+.08*noise(n,80,1600)
        x=filt(x,None,1900)
    elif kind=='current':
        x=noise(n,50,2100)*(.3+.16*np.sin(t*.8))+.025*tone(91+2*np.sin(t),t)
    return x
def music(battle=False,d=40):
    t=time(d);x=np.zeros((len(t),2));base=55
    chords=([0,7,12,15],[0,5,12,14],[0,7,10,15],[0,3,10,14])
    for j,chord in enumerate(chords):
        a=j*10;env=np.minimum(np.clip((t-a)/2,0,1),np.clip((a+12-t)/3,0,1))
        for k,note in enumerate(chord):
            f=base*2**(note/12);v=(tone(f*(1+.0008*np.sin(t*.4+k)),t)+.3*tone(f*2.001,t))*.04*env
            x[:,0]+=v*(.8 if k%2 else 1);x[:,1]+=v*(1 if k%2 else .8)
    x+=stereo(noise(len(t),70,1300)*.018,.5)
    beats=np.arange(0,d,.75 if battle else 3)
    for j,start in enumerate(beats):
        tt=t-start;env=np.where(tt>=0,np.exp(-np.maximum(tt,0)/(0.13 if battle else .5)),0)
        f=base*2**(([12,19,15,22,10,17,14,19][j%8])/12)
        v=tone(f,t)*env*(.11 if battle else .04)
        x[:,j%2]+=v;x[:,1-j%2]+=v*.5
        if battle and j%2==0:x+=stereo(tone(45+45*np.exp(-np.maximum(tt,0)*30),t)*env*.08)
    return fade(reverb(x,.3),2,3)
write('01_menu_music','Музыка главного меню — тревожное ожидание',music(), 'Музыка',True,peak=.42)
write('02_combat_music','Музыка боя — нарастающая угроза',music(True),'Музыка',True,peak=.48)
for id,title,kind in [('03_ocean','Волны у причала','ocean'),('04_depth','Глубина — гул воды и дальние сигналы','depth'),('05_engine','Двигатель и вентиляция кабины','engine'),('06_current','Поток воды и течение','current')]:write(id,title,ambience(kind),'Окружение',True,peak=.38)
t=time(3);env=np.sin(np.pi*t/3)**1.3
write('07_manoeuvre','Манёвр аппарата — двигатель и поток',noise(len(t),80,1600)*env*.2+tone(65+30*env,t)*env*.1,'Аппарат')
for j in range(2):
    t=time(1.7+j*.25);env=np.sin(np.pi*t/t[-1])**2
    x=tone(185+26*np.sin(t*3+j)+2*np.sin(t*73),t)*env*.08+noise(len(t),100,1500)*env*.12
    write(f'08_creak_{j+1}',f'Скрип корпуса — вариант {j+1}',reverb(x,.4),'Аппарат')
for j in range(3):
    t=time(.65);x=tone(46+140*np.exp(-t*28)*(1+j*.06),t)*np.exp(-t*12)*.6
    x+=noise(len(t),120,5100)*np.exp(-t*35)*.25+tone(680-j*55,t)*np.exp(-t*22)*.035
    write(f'09_shot_{j+1}',f'Импульсная пушка — выстрел {j+1}',reverb(x,.25),'Оружие',peak=.68)
t=time(.8);x=noise(len(t),180,2600)*np.sin(np.pi*t/.8)**2*.22+tone(310+200*t,t)*np.sin(np.pi*t/.8)**2*.05
write('10_turret_servo','Поворот пушки — тихий сервопривод',x,'Оружие',peak=.36)
def creature(kind,action,j=0):
    d={'presence':2.4,'attack':1.15,'hit':.55,'death':2.1}[action];t=time(d);u=t/d
    f=(90 if kind=='rammer' else 195)+25*np.sin(u*4.2)+(50*u if action=='attack' else -35*u)
    if action=='hit':f+=95*np.exp(-t*8)
    if action=='death':f*=1-u*.5
    # Irregular voiced harmonics plus moving breath bands, no metallic oscillators.
    f*=1+.018*np.sin(t*23)+.025*np.sin(t*8.3+j)
    phase=2*np.pi*np.cumsum(f)/RATE
    v=sum(np.sin(phase*h+.2*np.sin(t*5+h))/h**1.3 for h in range(1,13))
    body=filt(v,120 if kind=='rammer' else 240,1700 if kind=='rammer' else 2600)
    breath=noise(len(t),230,1900 if kind=='rammer' else 3300)
    env=np.sin(np.pi*u)**(.8 if action=='presence' else .5)
    flutter=.72+.16*np.sin(t*17)+.08*np.sin(t*39)
    x=(body*.4+breath*.36)*env*flutter
    if action=='hit':x+=noise(len(t),100,1800)*np.exp(-t*21)*.2
    return reverb(filt(x,None,3000),.32)
for kind,label in [('rammer','Таранщик'),('hunter','Охотник')]:
    for action,ru in [('presence','приближение'),('attack','подготовка атаки'),('hit','попадание'),('death','гибель и уход в глубину')]:
        write(f'{kind}_{action}',f'{label} — {ru}',creature(kind,action),'Существа',peak=.56)
for j in range(2):
    t=time(.5);x=noise(len(t),80,2800)*np.exp(-t*19)*.3+tone(95+40*np.exp(-t*40),t)*np.exp(-t*15)*.25
    write(f'impact_flesh_{j+1}',f'Попадание по существу — вариант {j+1}',x,'Попадания',peak=.58)
t=time(1.7);x=noise(len(t),40,900)*np.exp(-t*9)*.4
for f,a in [(67,.3),(134,.15),(207,.08),(360,.04)]:x+=tone(f,t)*np.exp(-t*(3+f/130))*a
write('impact_hull','Удар по корпусу — тяжёлый глухой толчок',reverb(x,.35),'Попадания',peak=.64)
def chime(notes,duration=.5):
    t=time(duration+len(notes)*.16);x=np.zeros(len(t))
    for i,f in enumerate(notes):
        tt=t-i*.16;env=np.where(tt>=0,np.exp(-np.maximum(tt,0)*10),0)*np.clip(tt*180,0,1)
        x+=(tone(f,t)+.18*tone(f*2,t))*env*.25
    return reverb(x,.22)
for id,title,notes in [('ui_hover','Меню — наведение',[880]),('ui_select','Меню — выбор',[660,990]),('ui_back','Меню — назад',[880,660]),('ui_start','Запуск погружения',[220,330,440]),('ui_pause','Пауза',[440,330]),('ui_resume','Продолжение',[330,440])]:write(id,title,chime(notes),'Интерфейс',peak=.27)
for id,title,notes in [('alarm_low','Предупреждение — мало прочности',[392,392]),('alarm_critical','Предупреждение — критический корпус',[622,466,622])]:write(id,title,chime(notes,.7),'Предупреждения',peak=.47)
for id,title,notes in [('result_win','Победа — база достигнута',[220,329.63,440,554.37]),('result_loss','Поражение — связь потеряна',[311.13,261.63,196,98])]:
    t=time(4.2);x=np.zeros((len(t),2))
    for i,f in enumerate(notes):
        tt=t-i*.37;env=np.where(tt>=0,np.exp(-np.maximum(tt,0)*1.7),0)*np.clip(tt*25,0,1)
        v=(tone(f,t)+.25*tone(f*2,t))*env*.18;x[:,0]+=v;x[:,1]+=v*.95
    write(id,title,fade(reverb(x,.4),.01,.8),'Завершение',peak=.5)
voice=PiperVoice.load(str(W/'voice/denis.onnx'))
parts=[]
for digit,word in [(3,'Три.'),(2,'Два.'),(1,'Один.')]:
    path=W/f'voice/count_{digit}.wav'
    with wave.open(str(path),'wb') as f:voice.synthesize_wav(word,f,SynthesisConfig(length_scale=.85,noise_scale=.4,noise_w_scale=.5))
    sr,x=wavfile.read(path);x=x.astype(np.float64)/32768;x=resample_poly(x,2,1)
    idx=np.flatnonzero(abs(x)>.007)
    if len(idx):x=x[max(0,idx[0]-int(.012*RATE)):min(len(x),idx[-1]+int(.06*RATE))]
    if len(x)>.84*RATE:
        from scipy.signal import resample
        x=resample(x,int(.84*RATE))
    x=filt(x,150,6200);x=reverb(x,.13)
    write(f'voice_{digit}',f'Бортовой голос — «{word[:-1]}»',x,'Голос',source='Piper ru_RU-denis-medium',peak=.6)
    part=np.zeros(RATE);part[:len(x)]=sounds[f'voice_{digit}'];parts.append(part)
countdown=np.concatenate(parts+[np.zeros(int(RATE*.25))]);write('countdown_review','Отсчёт — «Три… два… один…»',countdown,'Голос',source='Piper ru_RU-denis-medium',peak=.6)
ffmpeg=imageio_ffmpeg.get_ffmpeg_exe()
def mp3(src,dest):
    subprocess.run([ffmpeg,'-hide_banner','-loglevel','error','-y','-i',str(src),'-codec:a','libmp3lame','-b:a','192k',str(dest)],check=True)
for r in records:mp3(RAW/r['wav'],OUT/(r['id']+'.mp3'))
def group(id,title,items):
    out=[];timings=[];pos=0
    for key in items:
        x=sounds[key];x=stereo(x);timings.append(dict(id=key,start=round(pos,2),title=next(r['title'] for r in records if r['id']==key)));out.extend([x,np.zeros((int(RATE*.7),2))]);pos+=(len(x)/RATE+.7)
    path=W/(id+'.wav');wavfile.write(path,RATE,np.int16(np.concatenate(out)*32767));mp3(path,OUT/(id+'.mp3'));groups.append(dict(id=id,title=title,items=timings))
group('preview_creaks','Скрипы корпуса — два варианта',['08_creak_1','08_creak_2'])
group('preview_shots','Выстрелы — три варианта',['09_shot_1','09_shot_2','09_shot_3'])
group('preview_rammer','Таранщик: приближение → атака → попадание → гибель',[f'rammer_{x}' for x in ['presence','attack','hit','death']])
group('preview_hunter','Охотник: приближение → атака → попадание → гибель',[f'hunter_{x}' for x in ['presence','attack','hit','death']])
group('preview_hits','Попадания по существам — два варианта',['impact_flesh_1','impact_flesh_2'])
group('preview_ui','Меню: наведение → выбор → назад → запуск → пауза → продолжение',[f'ui_{x}' for x in ['hover','select','back','start','pause','resume']])
group('preview_alarms','Предупреждения: мало прочности → критический корпус',['alarm_low','alarm_critical'])
manifest=dict(status='Для прослушивания. Не утверждено и не подключено в Unity.',sample_rate=RATE,records=records,groups=groups)
(OUT/'Список_звуков.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
(RAW/'manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
cards=[]
for r in records:
    cards.append(f'<article data-category="{html.escape(r["category"])}"><small>{html.escape(r["category"])}</small><h2>{html.escape(r["title"])}</h2><p>{r["seconds"]} с · {"Фон для зацикливания" if r["loop"] else "Отдельный эффект"}</p><audio controls preload="none" src="{r["id"]}.mp3"></audio></article>')
page='''<!doctype html><html lang="ru"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Deep Signal — звуки на утверждение</title><style>body{margin:0;background:#07151d;color:#e3f4f6;font:16px system-ui}main{max-width:1150px;margin:auto;padding:40px 24px}h1{font-size:36px}p{color:#94b3bc}section{display:grid;grid-template-columns:repeat(auto-fit,minmax(300px,1fr));gap:16px}article{padding:22px;background:#102631;border:1px solid #24505a;border-radius:14px}h2{font-size:18px;min-height:48px}small{color:#59d5cd}audio{width:100%}button{background:#24505a;color:white;border:0;padding:10px 16px;margin:0 8px 20px 0;border-radius:8px;cursor:pointer}</style><main><h1>DEEP SIGNAL / звук</h1><p>Первый набор на утверждение. В игру ещё не добавлен. Каждый звук можно заменить отдельно.</p><p>Музыка и эффекты синтезированы для проекта. Отсчёт — синтетический русский голос Piper Denis. Это прослушивание отдельных файлов, не финальное сведение игры.</p><button onclick="document.querySelectorAll('audio').forEach(a=>a.pause())">Остановить всё</button><section>'''+''.join(cards)+'''</section></main><script>document.querySelectorAll('audio').forEach(a=>a.addEventListener('play',()=>document.querySelectorAll('audio').forEach(b=>{if(a!==b)b.pause()})))</script></html>'''
(OUT/'Прослушать_все_звуки.html').write_text(page,encoding='utf-8')
readme='# Звуки Deep Signal — набор 01 на утверждение\n\nСтатус: пользователь ещё не прослушал и не утвердил. В Unity не подключено.\n\n'
readme+='Все эффекты и две музыкальные дорожки синтезированы специально для проекта из осцилляторов и шума; сторонние музыкальные записи и сэмплы не использованы. Нулевая стоимость. Никаких подписок.\n\n'
readme+='Отсчёт: Piper, ru_RU-denis-medium. Репозиторий моделей указан как MIT; карточка конкретного голоса указывает датасет CC0. Источник: https://huggingface.co/rhasspy/piper-voices/blob/main/ru/ru_RU/denis/medium/MODEL_CARD ; датасет: https://github.com/OHF-Voice/voice-datasets . Модель и синтезатор в сборку игры не включаются, только WAV.\n\n'
readme+='Формат исходников: PCM WAV 44.1 kHz, 16 bit, mono/stereo. MP3 — только для удобного прослушивания. Рендер-пайплайн не влияет на аудио. После одобрения нужны импорт в Unity, микшер «Музыка/Эффекты», пространственное размещение и привязка к событиям. Фоны имеют мягкие края; бесшовный loop и уровни микса проверяются при подключении.\n\n'
readme+='| ID | Назначение | Длительность |\n|---|---|---|\n'+''.join(f'| {r["id"]} | {r["title"]} | {r["seconds"]} с |\n' for r in records)
(OUT/'Звуки_на_утверждение.md').write_text(readme,encoding='utf-8');(ROOT/'Docs/Audio_Review_v01.md').write_text(readme,encoding='utf-8')
shutil.copy2(W/'voice/MODEL_CARD.txt',OUT/'Piper_Denis_Model_Card.txt')
lic=ROOT/'Licenses/Audio';lic.mkdir(parents=True,exist_ok=True);shutil.copy2(W/'voice/MODEL_CARD.txt',lic/'Piper_Denis_Model_Card.txt')
shutil.make_archive(str(OUT.parent/'DeepSignal_Все_звуки_на_утверждение'),'zip',OUT)
print(json.dumps(dict(files=len(records),preview_groups=len(groups),output=str(OUT),max_peak=max(r['peak_db'] for r in records)),ensure_ascii=False))
