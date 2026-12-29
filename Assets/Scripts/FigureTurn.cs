using UnityEngine;
using UnityEngine.Serialization;

public class FigureTurn : MonoBehaviour
{
    private TurnManager turnManager;
    [SerializeField] private TurnManager.Team team;
    [SerializeField] private float actionPointsUsed = 1;
    [SerializeField] private bool isGivingActionPoints;
    [SerializeField]
    [FormerlySerializedAs("tilesMovement")]
    private TilesMovement figureMovement;
    [SerializeField]
    private string networkId;
    private bool couldActLastFrame;
    private MaterialPropertyBlock propertyBlock;
    private TilesGenerator tilesGenerator;
    public TurnManager.Team Team
    {
        get
        {
            return team;
        }
    }

    public string NetworkId
    {
        get
        {
            return networkId;
        }
    }

    public TilesMovement Movement
    {
        get
        {
            return figureMovement != null ? figureMovement : GetComponent<TilesMovement>();
        }
    }

    public bool GivesActionPoints
    {
        get
        {
            return isGivingActionPoints;
        }
    }

    public bool CanActLocally
    {
        get
        {
            return turnManager == null || turnManager.CanActLocally(team);
        }
    }

    public bool TryGetCostInHalfActions(out int cost)
    {
        return TurnManager.TryGetHalfActions(actionPointsUsed, out cost);
    }

    public bool TryBeginLocalMove()
    {
        if (!TryGetCostInHalfActions(out int cost))
        {
            Debug.LogWarning(name + ": задай Action Points Used с шагом 0,5, начиная с 0,5.");
            return false;
        }

        return turnManager == null || turnManager.TryBeginLocalMove(this, cost);
    }

    public void ConfigureNetworkFigure(string figureId, TurnManager.Team ownerTeam)
    {
        networkId = figureId;
        team = ownerTeam;
        if (figureMovement == null)
        {
            figureMovement = GetComponent<TilesMovement>();
        }
    }

    void Start()
    {
        tilesGenerator = GameObject.FindWithTag("MapManager").GetComponent<TilesGenerator>();
        figureMovement = GetComponent<TilesMovement>();
        if (figureMovement == null || figureMovement.gameObject != gameObject)
        {
            Debug.LogError("[LAN] " + name + ": FigureTurn должен ссылаться на TilesMovement этой же фигуры.");
            enabled = false;
            return;
        }

        GameObject turnManagerObject = GameObject.FindGameObjectWithTag("TurnManager");
        turnManager = turnManagerObject != null ? turnManagerObject.GetComponent<TurnManager>() : null;
        if (turnManager != null)
        {
            turnManager.OnTurnStart.AddListener(TurnStart);
            turnManager.OnTurnEnd.AddListener(TurnEnd);
        }

        figureMovement.OnVisualMovementEnd += FinishLocalMove;
        if (UsesNetworkRules())
        {
            figureMovement.enabled = true;
            couldActLastFrame = LanMultiplayer.Instance.CanLocalTeamAct(team);
            if (!couldActLastFrame)
            {
                figureMovement.UnSelect();
            }
        }

        if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();

        if (figureMovement.FigureVisual == null) return;

        SpriteRenderer visual = figureMovement.FigureVisual;
        Color colorLighter = turnManager.GetColorLighter(team);
        Color ColorLight = turnManager.GetColorLight(team);
        Color ColorDark = turnManager.GetColorDark(team);
        Color ColorDarker = turnManager.GetColorDarker(team);
        Color ColorDarkest = turnManager.GetColorDarkest(team);

        visual.GetPropertyBlock(propertyBlock);

        propertyBlock.SetColor("_NewColor1", ColorLight);
        propertyBlock.SetColor("_NewColor2", ColorDark);
        propertyBlock.SetColor("_NewColor3", ColorDarker);
        propertyBlock.SetColor("_NewColor4", ColorDarkest);
        propertyBlock.SetColor("_NewColor5", colorLighter);

        visual.SetPropertyBlock(propertyBlock);
    }

    private static bool UsesNetworkRules()
    {
        return LanMultiplayer.Instance != null && LanMultiplayer.Instance.UsesNetworkRules;
    }

    private void TurnStart(TurnManager.Team currentTeam)
    {
        if (UsesNetworkRules())
        {
            figureMovement.enabled = true;
            return;
        }

        if (team == currentTeam)
        {
            figureMovement.enabled = true;
        }
    }

    private void TurnEnd(TurnManager.Team currentTeam)
    {
        if (UsesNetworkRules())
        {
            return;
        }

        if (team == currentTeam)
        {
            figureMovement.enabled = false;
        }
    }

    private void FinishLocalMove()
    {
        if (UsesNetworkRules())
        {
            return;
        }

        turnManager?.FinishLocalMove(this);
    }

    private void Update()
    {
        if (!UsesNetworkRules())
        {
            return;
        }

        figureMovement.enabled = true;
        bool canAct = LanMultiplayer.Instance.CanLocalTeamAct(team);
        if (couldActLastFrame && !canAct)
        {
            figureMovement.UnSelect();
        }

        couldActLastFrame = canAct;
    }

    private void OnDestroy()
    {
        if (turnManager != null)
        {
            turnManager.OnTurnStart.RemoveListener(TurnStart);
            turnManager.OnTurnEnd.RemoveListener(TurnEnd);
        }

        if (figureMovement != null)
        {
            figureMovement.OnVisualMovementEnd -= FinishLocalMove;
        }
    }

    private void OnDisable()
    {
        if (!UsesNetworkRules())
        {
            turnManager?.FinishLocalMove(this);
        }
    }
}
