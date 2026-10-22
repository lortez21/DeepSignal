using UnityEngine;
namespace DeepSignal.Gameplay
{
    public sealed class TrainingBeacon : CombatTarget
    {
        private bool hit;
        public void ResetTarget()
        {
            hit=false;
            foreach(var c in GetComponentsInChildren<Collider>(true))c.enabled=true;
            foreach(var r in GetComponentsInChildren<Renderer>(true))r.enabled=true;
        }
        public override bool CanBeHit => !hit;
        public override void TakeHit(int damage)
        {
            if(hit || damage<=0)return;
            hit=true;
            foreach(var c in GetComponentsInChildren<Collider>())c.enabled=false;
            foreach(var r in GetComponentsInChildren<Renderer>())r.enabled=false;
        }
    }
}
