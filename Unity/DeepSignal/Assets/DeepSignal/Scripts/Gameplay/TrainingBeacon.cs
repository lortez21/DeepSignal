using UnityEngine;
namespace DeepSignal.Gameplay
{
    public sealed class TrainingBeacon : CombatTarget
    {
        private bool hit;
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
