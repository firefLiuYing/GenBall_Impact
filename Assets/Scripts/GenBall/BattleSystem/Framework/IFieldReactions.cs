using UnityEngine;

namespace GenBall.BattleSystem.Framework
{
    // Optional scene interactions registered on the local player.
    public interface IFieldReactions
    {
        bool Intercept(Vector3 start, Vector3 end);
        void AcidLanded(Vector3 center, float radius);
    }
}
