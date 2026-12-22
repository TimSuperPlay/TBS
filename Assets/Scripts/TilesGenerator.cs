using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.Tilemaps;

public class TilesGenerator : MonoBehaviour
{
    [SerializeField] Tilemap tilemap;
    [SerializeField][FormerlySerializedAs("size")] Vector2Int mapSize;
    [SerializeField] TileConfig[] tileConfigs;
    [Range(0, 255)][SerializeField] float heatThreshold, heightThreshold;
    [SerializeField] float perlinNoiseScale = 100f;

    private static readonly Vector2Int[] directions =
    {
        Vector2Int.up,
        Vector2Int.down,
        Vector2Int.left,
        Vector2Int.right
    };

    private readonly Dictionary<Vector2Int, Vector2> heatAndHeight = new();
    private readonly Dictionary<Vector2Int, TileConfig> spawnedTiles = new();
    private readonly Dictionary<TileConfig, Tile> unityTiles = new();

    public Dictionary<Vector2Int, TileConfig> SpawnedTiles
    {
        get
        {
            return spawnedTiles;
        }
    }

    public TileConfig[] Configs
    {
        get
        {
            return tileConfigs;
        }
    }

    public int Revision { get; private set; }

    private bool networkBoardApplied;

    public bool HasWorldTile(Vector3 world)
    {
        return tilemap != null && tilemap.HasTile(tilemap.WorldToCell(world));
    }

    public bool TryGetWorldTile(Vector3 world, out TileConfig config)
    {
        config = null;
        return tilemap != null && spawnedTiles.TryGetValue((Vector2Int)tilemap.WorldToCell(world), out config);
    }

    public void ReplaceWorldTile(Vector3 world, TileConfig config)
    {
        if (tilemap == null)
        {
            return;
        }

        Vector2Int cell = (Vector2Int)tilemap.WorldToCell(world);
        ReplaceTile(cell, config, false);
    }

    public void ApplyNetworkTiles(LanTileState[] cells, Dictionary<string, TileConfig> catalog)
    {
        foreach (var cell in cells)
        {
            if (!catalog.ContainsKey(cell.config))
            {
                throw new System.InvalidOperationException("Не найден TileConfig: " + cell.config);
            }
        }

        networkBoardApplied = true;
        tilemap.ClearAllTiles();
        spawnedTiles.Clear();
        foreach (var cell in cells)
        {
            var config = catalog[cell.config];
            spawnedTiles[new Vector2Int(cell.x, cell.y)] = config;
            tilemap.SetTile(new Vector3Int(cell.x, cell.y, 0), GetUnityTile(config));
        }

        tilemap.RefreshAllTiles();
    }

    private void Start()
    {
        if (!networkBoardApplied)
        {
            Generate();
        }
    }

    private void Generate()
    {
        tilemap.ClearAllTiles();
        spawnedTiles.Clear();
        unityTiles.Clear();
        CreateHeatAndHeightMaps();
        for (int x = 0; x < mapSize.x; x++)
        {
            for (int y = 0; y < mapSize.y; y++)
            {
                Vector2Int position = new Vector2Int(x, y);
                TileConfig config = GetRandomTile(position);
                if (config == null && tileConfigs.Length > 0)
                {
                    config = tileConfigs[0];
                }

                spawnedTiles.Add(position, config);
            }
        }

        PrepareStartingAreas();
        CleanUpTerrain();

        foreach (KeyValuePair<Vector2Int, TileConfig> pair in spawnedTiles)
        {
            Vector3Int tilemapPosition = new Vector3Int(pair.Key.x, pair.Key.y, 0);
            Tile unityTile = GetUnityTile(pair.Value);
            tilemap.SetTile(tilemapPosition, unityTile);
        }

        Revision++;
        tilemap.RefreshAllTiles();

        if (!IsTheMapPlayeble())
        {
            Generate();
        }
    }

    private TileConfig GetRandomTile(Vector2Int position)
    {
        int totalChance = 0;
        foreach (TileConfig config in tileConfigs)
        {
            totalChance += GetChance(config, position);
        }

        if (totalChance <= 0)
        {
            return null;
        }

        int randomValue = UnityEngine.Random.Range(0, totalChance);
        int currentChance = 0;
        foreach (TileConfig config in tileConfigs)
        {
            currentChance += GetChance(config, position);
            if (randomValue < currentChance)
            {
                return config;
            }
        }

        return null;
    }

    private int GetChance(TileConfig config, Vector2Int position)
    {
        List<TileConfig> neighbours = GetNeighbours(position);
        if (neighbours.Count == 0)
        {
            return config.defaultChance;
        }

        int finalChance = config.defaultChance;
        foreach (TileConfig neighbourConfig in neighbours)
        {
            int chanceFromNewTile = GetChanceNear(config, neighbourConfig.tileName);
            int chanceFromNeighbour = GetChanceNear(neighbourConfig, config.tileName);
            if (chanceFromNewTile <= 0 || chanceFromNeighbour <= 0)
            {
                return 0;
            }
            finalChance += chanceFromNewTile;
        }

        Vector2 climate = heatAndHeight[position];
        float heatBonus = GetClimateBonus(config.Heat, climate.x, heatThreshold);
        float heightBonus = GetClimateBonus(config.Height, climate.y, heightThreshold);
        return (int)(finalChance + heatBonus + heightBonus);
    }

    private static float GetClimateBonus(float preferred, float actual, float threshold)
    {
        float difference = Math.Abs(preferred - actual);
        if (difference > threshold)
        {
            return 0;
        }

        return (255 - difference) * 3;
    }

    private List<TileConfig> GetNeighbours(Vector2Int position)
    {
        List<TileConfig> neighbours = new List<TileConfig>(4);
        foreach (Vector2Int direction in directions)
        {
            Vector2Int neighbourPosition = position + direction;
            if (spawnedTiles.TryGetValue(neighbourPosition, out TileConfig neighbourConfig))
            {
                neighbours.Add(neighbourConfig);
            }
        }

        return neighbours;
    }

    private int GetChanceNear(TileConfig config, string neighbourName)
    {
        foreach (Chances chance in config.neighbourSpawnChances)
        {
            if (chance.neighbour == neighbourName)
            {
                return chance.chance;
            }
        }

        return 0;
    }

    private List<Vector2Int> GetConnectedGroup(Vector2Int startPosition, string tileName)
    {
        List<Vector2Int> group = new List<Vector2Int>();
        HashSet<Vector2Int> visited = new HashSet<Vector2Int>();
        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        queue.Enqueue(startPosition);
        visited.Add(startPosition);
        while (queue.Count > 0)
        {
            Vector2Int currentPosition = queue.Dequeue();
            group.Add(currentPosition);
            foreach (Vector2Int direction in directions)
            {
                Vector2Int neighbourPosition = currentPosition + direction;
                if (visited.Contains(neighbourPosition))
                {
                    continue;
                }

                if (!spawnedTiles.TryGetValue(neighbourPosition, out TileConfig neighbourTile))
                {
                    continue;
                }

                if (neighbourTile.tileName != tileName)
                {
                    continue;
                }

                visited.Add(neighbourPosition);
                queue.Enqueue(neighbourPosition);
            }
        }

        return group;
    }

    private TileConfig GetMostCommonNeighbourAroundGroup(List<Vector2Int> group, string groupTileName)
    {
        Dictionary<string, int> counts = new Dictionary<string, int>();
        Dictionary<string, TileConfig> configs = new Dictionary<string, TileConfig>();
        foreach (Vector2Int groupPosition in group)
        {
            foreach (Vector2Int direction in directions)
            {
                Vector2Int neighbourPosition = groupPosition + direction;
                if (!spawnedTiles.TryGetValue(neighbourPosition, out TileConfig neighbourTile))
                {
                    continue;
                }

                if (neighbourTile.tileName == groupTileName)
                {
                    continue;
                }

                if (counts.ContainsKey(neighbourTile.tileName))
                {
                    counts[neighbourTile.tileName]++;
                }
                else
                {
                    counts.Add(neighbourTile.tileName, 1);
                    configs.Add(neighbourTile.tileName, neighbourTile);
                }
            }
        }

        string bestTileName = null;
        int bestCount = 0;
        foreach (KeyValuePair<string, int> pair in counts)
        {
            if (pair.Value > bestCount)
            {
                bestCount = pair.Value;
                bestTileName = pair.Key;
            }
        }

        if (bestTileName == null)
        {
            return null;
        }

        return configs[bestTileName];
    }

    private void PrepareStartingAreas()
    {
        int width = System.Math.Min(4, mapSize.x);
        int height = System.Math.Min(4, mapSize.y);
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                int right = mapSize.x - 1 - x;
                int top = mapSize.y - 1 - y;
                spawnedTiles[new Vector2Int(x, y)] = tileConfigs[0];
                spawnedTiles[new Vector2Int(right, y)] = tileConfigs[0];
                spawnedTiles[new Vector2Int(x, top)] = tileConfigs[0];
                spawnedTiles[new Vector2Int(right, top)] = tileConfigs[0];
            }
        }
    }

    private void CleanUpTerrain()
    {
        bool groupsMerged;
        bool tilesChanged;
        do
        {
            groupsMerged = RemoveSmallGroups();
            tilesChanged = SmoothTiles();
        }
        while (groupsMerged || tilesChanged);
    }

    private bool SmoothTiles()
    {
        bool changed = false;
        for (int x = 0; x < mapSize.x; x++)
        {
            for (int y = 0; y < mapSize.y; y++)
            {
                Vector2Int position = new Vector2Int(x, y);
                TileConfig replacement = GetReplacement(position);
                if (replacement == null)
                {
                    continue;
                }

                spawnedTiles[position] = replacement;
                changed = true;
            }
        }

        return changed;
    }

    private TileConfig GetReplacement(Vector2Int position)
    {
        TileConfig current = spawnedTiles[position];
        List<TileConfig> neighbours = GetNeighbours(position);
        int matchingCount = 0;
        TileConfig mostCommon = null;
        int highestCount = 0;

        foreach (TileConfig neighbour in neighbours)
        {
            if (neighbour.tileName == current.tileName)
            {
                matchingCount++;
                continue;
            }

            int count = 0;
            foreach (TileConfig other in neighbours)
            {
                if (other.tileName == neighbour.tileName)
                {
                    count++;
                }
            }

            if (count > highestCount)
            {
                mostCommon = neighbour;
                highestCount = count;
            }
        }

        return highestCount > matchingCount ? mostCommon : null;
    }

    private bool RemoveSmallGroups()
    {
        bool changed = false;
        HashSet<Vector2Int> checkedTiles = new HashSet<Vector2Int>();

        for (int x = 0; x < mapSize.x; x++)
        {
            for (int y = 0; y < mapSize.y; y++)
            {
                Vector2Int start = new Vector2Int(x, y);
                if (checkedTiles.Contains(start))
                {
                    continue;
                }

                TileConfig tile = spawnedTiles[start];
                List<Vector2Int> group = GetConnectedGroup(start, tile.tileName);
                checkedTiles.UnionWith(group);
                if (group.Count >= tile.minGroupSize)
                {
                    continue;
                }

                TileConfig replacement = GetMostCommonNeighbourAroundGroup(group, tile.tileName);
                if (replacement == null)
                {
                    continue;
                }

                foreach (Vector2Int position in group)
                {
                    spawnedTiles[position] = replacement;
                }

                changed = true;
            }
        }

        return changed;
    }

    private void CreateHeatAndHeightMaps()
    {
        heatAndHeight.Clear();
        float scale = perlinNoiseScale > 0 ? perlinNoiseScale : 100f;
        float offsetXHeat = UnityEngine.Random.Range(0, 9999999);
        float offsetYHeat = UnityEngine.Random.Range(0, 9999999);
        float offsetXHeight = UnityEngine.Random.Range(0, 9999999);
        float offsetYHeight = UnityEngine.Random.Range(0, 9999999);

        for (int x = 0; x < mapSize.x; x++)
        {
            for (int y = 0; y < mapSize.y; y++)
            {
                float heat = Mathf.PerlinNoise((x + offsetXHeat) / scale, (y + offsetYHeat) / scale);
                float height = Mathf.PerlinNoise((x + offsetXHeight) / scale, (y + offsetYHeight) / scale);
                heatAndHeight[new Vector2Int(x, y)] = new Vector2(heat * 255, height * 255);
            }
        }
    }
    bool IsTheMapPlayeble()
    {
        foreach (TileConfig tile in tileConfigs)
        {
            if (TileCount(tile.tileName) < tile.minGroupSize * 4) return false;
        }
        return true;
    }

    int TileCount(string tileName)
    {
        int count = 0;
        foreach (TileConfig tile in spawnedTiles.Values)
        {
            if (tile.tileName == tileName) count++;
        }
        return count;
    }

    public void ReplaceTile(Vector2Int position, TileConfig tile, bool isWithOffset = true)
    {
        if (!LanGameState.CanSimulate || tilemap == null || tile == null)
        {
            return;
        }

        Vector2Int cell = position;
        if (isWithOffset)
        {
            cell -= new Vector2Int(1, 1);
        }

        if (!spawnedTiles.ContainsKey(cell))
        {
            return;
        }

        spawnedTiles[cell] = tile;
        tilemap.SetTile((Vector3Int)cell, GetUnityTile(tile));
        Revision++;
    }

    private Tile GetUnityTile(TileConfig config)
    {
        if (unityTiles.TryGetValue(config, out Tile existingTile))
        {
            return existingTile;
        }

        Tile tile = ScriptableObject.CreateInstance<Tile>();
        tile.sprite = config.sprite;
        tile.name = config.tileName;
        unityTiles.Add(config, tile);
        return tile;
    }
}
