# Панели результата — предложение v01

23 октября 2026. **Макеты одобрены пользователем. Интерфейс реализован в этапе 7 отдельными редактируемыми элементами Unity.**

`HUD_Pilot_v01.png` — одобренный сгенерированный макет приборной панели. Надпись «Путь до базы» сохранена; название победы в реализации — «База достигнута». Реальные кадры находятся в `Captures/Unity_Stage07`.

`UI_Result_Concept_v01.png` — сгенерированный встроенным ImageGen макет на основе кадра кабины. Это не скриншот реализованного интерфейса. Числа приведены для примера, а не взяты из тестового прогона.

Предложение: одна панель перед игроком в текущей кабине, без перехода на другую сцену. Победа — холодный бирюзовый акцент, поражение — тёплый тревожный. Очки, время, пройденный маршрут, устранённые существа и остаток корпуса. Две крупные кнопки: «Повторить» и «В меню». Указатель правого контроллера и выбор правым курком; модель рук не требуется. Стрельба во время взаимодействия с панелью отключается.

Состояния игры, X-пауза, результат и полный сброс попытки реализованы в `Dive_Stage07`. Основное меню относится к следующему отдельному этапу. Местоположение и размер панели в VR ещё нужно проверить в гарнитуре.

## Запрос, использованный для встроенного ImageGen

```text
Create a high fidelity UI concept board for Deep Signal, a seated VR underwater combat game. This is a DESIGN PROPOSAL only, not a Unity screenshot. Use the provided screenshot as the background design reference and composite target: preserve the recognizable dark metal submarine cockpit, external guns and blue green underwater mood. Produce one wide landscape board with two equal side-by-side views of the cockpit. Put a crisp, readable, centered floating mission-result panel in each cockpit. Keep the surrounding cabin darkened behind each panel; remove the old temporary HUD text. No people or hands.
Left panel is victory, restrained cyan/teal thin edge and small checkmark. Right panel is defeat, restrained amber/red-orange thin edge and warning symbol. Both panels use exactly the same compact layout, matte almost opaque charcoal blue glass, clipped subtle corners, no elaborate ornamental machinery. Large clear Russian sans serif text, high contrast, generous spacing, two large buttons side by side at bottom. Main button "ПОВТОРИТЬ", secondary button "В МЕНЮ". A small cyan aim cursor on the main button can suggest controller pointing, without drawing a hand.
Board title at the top: "DEEP SIGNAL · КОНЦЕПТ ИНТЕРФЕЙСА"
Left panel exact text:
"ДОК ДОСТИГНУТ"
"Аппарат в безопасности"
"ОЧКИ  4625"
"ВРЕМЯ  8:00"  "МАРШРУТ  100%"
"УСТРАНЕНО  32"  "КОРПУС  65%"
"ПОВТОРИТЬ"  "В МЕНЮ"
Right panel exact text:
"СВЯЗЬ ПОТЕРЯНА"
"Корпус разрушен"
"ОЧКИ  2050"
"ВРЕМЯ  4:37"  "МАРШРУТ  58%"
"УСТРАНЕНО  18"  "КОРПУС  0%"
"ПОВТОРИТЬ"  "В МЕНЮ"
Small board footer outside the panels: "МАКЕТ ДЛЯ ОБСУЖДЕНИЯ · ЧИСЛА ДЛЯ ПРИМЕРА"
Do not add extra UI controls, ranks, medals, skill trees, progress bars or a main menu. Make the result attractive but practical to reproduce with standard Unity UI. Text legibility and restrained industrial design are the priority.
```
