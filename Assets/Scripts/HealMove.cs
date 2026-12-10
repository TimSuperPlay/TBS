using UnityEngine;

public class HealMove : MoveBehaviour
{
    public override void Activate(GameObject target, Vector2Int position, float amount)
    {
        target.GetComponent<Health>()?.DealHeal(amount);
    }
}
