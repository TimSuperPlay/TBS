using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class TurnManager : MonoBehaviour
{
    public enum Team
    {
        White,
        Black,
        Red,
        Blue
    }

    private Team currentTeam;
    public Team CurrentTeam
    {
        get
        {
            return currentTeam;
        }
    }

    public UnityEvent<Team> OnTurnStart;
    public UnityEvent<Team> OnTurnEnd;
    [SerializeField] Color black, red, blue;
    public Dictionary<Team, float> maxActionPoints;
    private float actionPointsLeft;
    private static bool UsesNetworkRules()
    {
        return LanMultiplayer.Instance != null && LanMultiplayer.Instance.UsesNetworkRules;
    }

    private void Start()
    {
        currentTeam = Team.White;
        if (UsesNetworkRules())
        {
            return;
        }

        OnTurnStart.Invoke(currentTeam);
    }

    private void Update()
    {
        if (UsesNetworkRules())
        {
            return;
        }

        /*if (Input.GetKeyDown("2"))
        {
            EndTurn();
        }*/
    }

    public void EndTurn(float ActionPoints)
    {
        if (UsesNetworkRules())
        {
            return;
        }
        actionPointsLeft -= ActionPoints;
        if (actionPointsLeft > 0) return;
        OnTurnEnd.Invoke(currentTeam);
        currentTeam = (Team)(((int)currentTeam + 1) % Enum.GetValues(typeof(Team)).Length);
        OnTurnStart.Invoke(currentTeam);
        actionPointsLeft = maxActionPoints[currentTeam];
        if (actionPointsLeft <= 0) EndTurn(0);
    }

    public void BeginNetworkTurn(Team team)
    {
        if (!LanGameState.UsesNetwork || !LanGameState.CanSimulate)
        {
            return;
        }

        OnTurnEnd?.Invoke(currentTeam);
        currentTeam = team;
        OnTurnStart?.Invoke(currentTeam);
    }
}
