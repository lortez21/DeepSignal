using UnityEngine;

namespace DeepSignal.Gameplay
{
    public abstract class CombatTarget : MonoBehaviour
    {
        public abstract bool CanBeHit { get; }
        public abstract void TakeHit(int damage);
    }
}
