using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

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
    [SerializeField] Color white, whiteShadow, whiteRim, whiteRimShadow, whiteRimLight,
        black, blackShadow, blackRim, blackRimShadow, blackRimLight,
        red, redShadow, redRim, redRimShadow, redRimLight,
        blue, blueShadow, blueRim, blueRimShadow, blueRimLight;
    private const int TeamCount = (int)Team.Blue + 1;
    private readonly long[] remainingHalfActions = new long[TeamCount];
    private FigureTurn movingFigure;
    private bool localTurnStarted;
    private float nextSourceCheck;

    public Color GetColorLighter(Team team)
    {
        if (team == Team.Black) return blackRimLight;
        else if (team == Team.Red) return redRimLight;
        else if (team == Team.Blue) return blueRimLight;
        else return whiteRimLight;
    }

    public Color GetColorLight(Team team)
    {
        if (team == Team.Black) return black;
        else if (team == Team.Red) return red;
        else if (team == Team.Blue) return blue;
        else return white;
    }

    public Color GetColorDark(Team team)
    {
        if (team == Team.Black) return blackShadow;
        else if (team == Team.Red) return redShadow;
        else if (team == Team.Blue) return blueShadow;
        else return whiteShadow;
    }

    public Color GetColorDarker(Team team)
    {
        if (team == Team.Black) return blackRim;
        else if (team == Team.Red) return redRim;
        else if (team == Team.Blue) return blueRim;
        else return whiteRim;
    }

    public Color GetColorDarkest(Team team)
    {
        if (team == Team.Black) return blackRimShadow;
        else if (team == Team.Red) return redRimShadow;
        else if (team == Team.Blue) return blueRimShadow;
        else return whiteRimShadow;
    }
    public static bool TryGetHalfActions(float price, out int cost)
    {
        double halfActions = price * 2.0;
        if (halfActions < 1 || halfActions > int.MaxValue || halfActions != Math.Truncate(halfActions))
        {
            cost = 0;
            return false;
        }

        cost = (int)halfActions;
        return true;
    }

    public static int[] CountActionSources()
    {
        int[] limits = new int[TeamCount];
        foreach (FigureTurn figure in FindObjectsByType<FigureTurn>(FindObjectsSortMode.None))
        {
            int slot = (int)figure.Team;
            if (!figure.isActiveAndEnabled || !figure.GivesActionPoints || slot < 0 || slot >= TeamCount
                || figure.Movement == null || figure.Movement.gameObject != figure.gameObject)
            {
                continue;
            }

            if (!figure.TryGetComponent(out Health health) || health.Current > 0)
            {
                limits[slot]++;
            }
        }

        return limits;
    }

    private void Start()
    {
        if (LanGameState.UsesNetwork)
        {
            return;
        }

        currentTeam = Team.Blue;
        AdvanceLocalTurn();
    }

    private void Update()
    {
        if (!LanGameState.UsesNetwork && movingFigure == null && remainingHalfActions[(int)currentTeam] <= 0
            && Time.unscaledTime >= nextSourceCheck)
        {
            AdvanceLocalTurn();
        }
    }

    public bool CanActLocally(Team team)
    {
        return !LanGameState.UsesNetwork && localTurnStarted && team == currentTeam
            && movingFigure == null && remainingHalfActions[(int)team] > 0;
    }

    public bool TryBeginLocalMove(FigureTurn figure, int cost)
    {
        if (cost <= 0 || !CanActLocally(figure.Team))
        {
            return false;
        }

        remainingHalfActions[(int)currentTeam] -= cost;
        movingFigure = figure;
        return true;
    }

    public void FinishLocalMove(FigureTurn figure)
    {
        if (movingFigure == figure)
        {
            movingFigure = null;
        }
    }

    public void EndTurn(float actionPoints)
    {
        if (CanActLocally(currentTeam) && TryGetHalfActions(actionPoints, out int cost))
        {
            remainingHalfActions[(int)currentTeam] -= cost;
        }
    }

    private void AdvanceLocalTurn()
    {
        if (!Array.Exists(CountActionSources(), count => count > 0))
        {
            nextSourceCheck = Time.unscaledTime + .25f;
            return;
        }

        FigureTurn[] figures = FindObjectsByType<FigureTurn>(FindObjectsSortMode.None);
        Team previousTeam = currentTeam;
        for (int offset = 1; offset <= TeamCount; offset++)
        {
            Team nextTeam = (Team)(((int)previousTeam + offset) % TeamCount);
            if (!Array.Exists(figures, figure => figure.isActiveAndEnabled && figure.Team == nextTeam))
            {
                continue;
            }

            if (localTurnStarted)
            {
                OnTurnEnd?.Invoke(currentTeam);
            }

            currentTeam = nextTeam;
            remainingHalfActions[(int)nextTeam] += 2L * CountActionSources()[(int)nextTeam];
            localTurnStarted = true;
            OnTurnStart?.Invoke(nextTeam);
            if (remainingHalfActions[(int)nextTeam] > 0)
            {
                return;
            }
        }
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
