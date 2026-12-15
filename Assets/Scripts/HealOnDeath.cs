using System;
using UnityEngine;

public class HealOnDeath : DieBehaviour
{
    [SerializeField]
    private float healAmount = 1f;

    public override void Activate(Vector2Int position)
    {
        int team = LanWorldReplicator.TeamOf(gameObject);
        if (!LanGameState.CanSimulate || team < 0)
        {
            return;
        }

        foreach (TilesMovement figure in FindObjectsByType<TilesMovement>(FindObjectsSortMode.None))
        {
            if (figure.gameObject == gameObject || LanWorldReplicator.TeamOf(figure.gameObject) != team)
            {
                continue;
            }

            Vector2Int offset = figure.Coordinates - position;
            if (Math.Max(Math.Abs(offset.x), Math.Abs(offset.y)) == 1 && figure.TryGetComponent(out Health health))
            {
                health.DealHeal(healAmount);
            }
        }
    }
}
