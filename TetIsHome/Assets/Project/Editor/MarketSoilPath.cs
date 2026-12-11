using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Luoi di bo tren lop duong (vd layer_ground_road) da son len Terrain cua cho:
/// - O "duong" = lop duong chiem uu the. Chi di tren o duong, khong bao gio ra co.
/// - O duong bi vat the (sap, thung, cay, nguoi dung) chiem: van di duoc nhung bi phat rat nang,
///   nen NPC vong tranh neu con loi, va khong bi ket khi vat the chan ngang duong.
/// - Tim duong A* roi rut gon thanh it diem re.
/// Dung trong Editor de dat tuyen di cho NPC (khong chay luc choi game).
/// </summary>
public sealed class MarketSoilPath
{
    private const float AgentRadius = 0.35f;
    private const float BlockedCost = 25f; // o duong bi vat the chiem: di qua ton gap 25 lan
    // Di giua duong: o cang gan mep cang ton (gap 1 + EdgeCost / khoang cach^2); khong co thi A* om sat mep trong khuc cua
    private const float EdgeCost = 12f;
    // Doan thang khi rut gon phai cach mep it nhat ti le nay cua khoang cach mep o hai dau (khong cat cheo sat mep)
    private const float KeepCenterRatio = 0.6f;

    private readonly Terrain terrain;
    private readonly Vector3 origin;
    private readonly float cell;
    private readonly int width, height;
    private readonly bool[,] walkable; // duong + trong
    private readonly bool[,] road;     // duong (ke ca bi chiem)
    private float[,] edgeDist;         // khoang cach (so o) toi mep duong, tinh khi can

    public int WalkableCount { get; }
    public int RoadCount { get; private set; }

    /// <summary>Vat the nao chan bao nhieu o duong (nhieu nhat truoc).</summary>
    public List<string> BlockedBy { get; private set; } = new List<string>();
    public string SoilLayerName { get; }

    private MarketSoilPath(Terrain terrain, Vector3 origin, float cell, int width, int height,
        bool[,] road, bool[,] walkable, int count, string layer)
    {
        this.road = road;
        this.terrain = terrain;
        this.origin = origin;
        this.cell = cell;
        this.width = width;
        this.height = height;
        this.walkable = walkable;
        WalkableCount = count;
        SoilLayerName = layer;
    }

    // ------------------------------------------------------------------ dung luoi

    /// <summary>Tao luoi tu Terrain trong scene. Tra ve null (kem ly do) neu khong co lop dat.</summary>
    public static MarketSoilPath Build(Scene scene, float cellSize, out string error)
    {
        error = null;
        var terrain = scene.GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<Terrain>(true))
            .FirstOrDefault(t => t.terrainData != null);
        if (terrain == null)
        {
            error = "Khong thay Terrain trong scene";
            return null;
        }

        var data = terrain.terrainData;
        int aw = data.alphamapWidth, ah = data.alphamapHeight;
        if (data.terrainLayers == null || data.terrainLayers.Length == 0)
        {
            error = "Terrain chua son lop nao";
            return null;
        }

        float[,,] alpha = data.GetAlphamaps(0, 0, aw, ah);
        int soilLayer = FindSoilLayer(data, alpha);
        if (soilLayer < 0)
        {
            error = "Terrain khong co lop duong (ten co road / path / soil / dirt / sand) duoc son";
            return null;
        }
        Vector3 tPos = terrain.transform.position;
        Vector3 size = data.size;

        int w = Mathf.Max(1, Mathf.FloorToInt(size.x / cellSize));
        int h = Mathf.Max(1, Mathf.FloorToInt(size.z / cellSize));
        var walk = new bool[w, h];
        var roadMask = new bool[w, h];

        // 1. O co lop duong chiem uu the
        int roadCells = 0;
        for (int x = 0; x < w; x++)
        for (int z = 0; z < h; z++)
        {
            float u = (x + 0.5f) * cellSize / size.x;
            float v = (z + 0.5f) * cellSize / size.z;
            int ax = Mathf.Clamp(Mathf.RoundToInt(u * (aw - 1)), 0, aw - 1);
            int az = Mathf.Clamp(Mathf.RoundToInt(v * (ah - 1)), 0, ah - 1);
            roadMask[x, z] = walk[x, z] = alpha[az, ax, soilLayer] >= 0.5f;
            if (walk[x, z]) roadCells++;
        }

        // 2. Bo o bi vat the chiem (quay, cot, thung, chau, nguoi dung...): chi tinh phan thap nguoi va vao duoc
        var blockedBy = new Dictionary<string, int>();
        foreach (var (owner, area) in ObstacleFootprints(scene, terrain))
        {
            int x0 = Mathf.FloorToInt((area.xMin - AgentRadius - tPos.x) / cellSize);
            int x1 = Mathf.FloorToInt((area.xMax + AgentRadius - tPos.x) / cellSize);
            int z0 = Mathf.FloorToInt((area.yMin - AgentRadius - tPos.z) / cellSize);
            int z1 = Mathf.FloorToInt((area.yMax + AgentRadius - tPos.z) / cellSize);
            for (int x = Mathf.Max(0, x0); x <= Mathf.Min(w - 1, x1); x++)
            for (int z = Mathf.Max(0, z0); z <= Mathf.Min(h - 1, z1); z++)
            {
                if (walk[x, z] && roadMask[x, z])
                {
                    blockedBy.TryGetValue(owner, out int n);
                    blockedBy[owner] = n + 1;
                }
                walk[x, z] = false;
            }
        }

        int count = 0;
        foreach (bool c in walk)
            if (c) count++;

        string layerName = data.terrainLayers[soilLayer] != null ? data.terrainLayers[soilLayer].name : "?";
        if (roadCells == 0)
            error = "Lop '" + layerName + "' khong co o nao duoc son dam (>= 50%)";

        return new MarketSoilPath(terrain, tPos, cellSize, w, h, roadMask, walk, count, layerName)
        {
            RoadCount = roadCells,
            BlockedBy = blockedBy.OrderByDescending(kv => kv.Value)
                .Select(kv => kv.Value + " o duong (" + (kv.Value * cellSize * cellSize).ToString("F1") + " m2): " + kv.Key)
                .ToList()
        };
    }

    /// <summary>
    /// Lop duong = lop co ten giong duong (road, path, soil, dirt, sand...) va duoc son nhieu nhat
    /// (o co trong so >= 0.5). Khong theo thu tu ten vi co the co lop "MarketSoil" tao san nhung bo trong.
    /// </summary>
    private static int FindSoilLayer(TerrainData data, float[,,] alpha)
    {
        var layers = data.terrainLayers;
        string[] keys = { "road", "path", "duong", "soil", "dirt", "sand", "dat" };
        int aw = alpha.GetLength(1), ah = alpha.GetLength(0);
        int best = -1, bestCount = 0;

        for (int i = 0; i < layers.Length; i++)
        {
            string n = layers[i] != null ? layers[i].name.ToLowerInvariant() : "";
            if (!keys.Any(k => n.Contains(k)))
                continue;

            int count = 0;
            for (int z = 0; z < ah; z += 2)
            for (int x = 0; x < aw; x += 2)
                if (alpha[z, x, i] >= 0.5f)
                    count++;

            if (count > bestCount)
            {
                best = i;
                bestCount = count;
            }
        }

        return best;
    }

    private const float LowBand = 0.15f;  // cao hon mat dat 15 cm moi tinh (bo tham, vach ke, co)
    private const float HighBand = 1.4f;  // cao hon 1.4 m: mai che, den long, bang ron -> di ben duoi duoc

    /// <summary>
    /// Vung (XZ) ma vat the chiem o tam nguoi va vao: voi mesh thuong, cat tung tam giac theo dai
    /// do cao [mat dat + 0.15 m, mat dat + 1.4 m] va lay hinh chu nhat bao phan con lai.
    /// Mai che rong hay den long treo khong lam chan duong ben duoi.
    /// Mesh co xuong (nguoi, con vat): dung khoi bao.
    /// </summary>
    private static IEnumerable<(string owner, Rect area)> ObstacleFootprints(Scene scene, Terrain terrain)
    {
        float tY = terrain.transform.position.y;
        foreach (var root in scene.GetRootGameObjects())
        foreach (var r in root.GetComponentsInChildren<Renderer>(false))
        {
            if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer)
                continue;
            if (r.GetComponentInParent<NPCController>() != null || r.GetComponentInParent<Terrain>() != null ||
                r.GetComponentInParent<PlayerMovement>() != null)
                continue; // NPC, Player di chuyen duoc: khong phai vat can co dinh

            var b = r.bounds;
            float groundAtCenter = terrain.SampleHeight(b.center) + tY;
            if (b.min.y > groundAtCenter + HighBand + 0.5f || b.max.y < groundAtCenter + LowBand)
                continue; // ca vat the treo cao, hoac nam sat dat

            string owner = Owner(r.transform);
            var filter = r is MeshRenderer ? r.GetComponent<MeshFilter>() : null;
            var mesh = filter != null ? filter.sharedMesh : null;
            if (mesh == null)
            {
                if (b.size.x * b.size.z <= 300f)
                    yield return (owner, new Rect(b.min.x, b.min.z, b.size.x, b.size.z));
                continue;
            }

            var m = r.transform.localToWorldMatrix;
            var verts = mesh.vertices;
            var world = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++)
                world[i] = m.MultiplyPoint3x4(verts[i]);

            var tris = mesh.triangles;
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                Vector3 a = world[tris[t]], c = world[tris[t + 1]], d = world[tris[t + 2]];
                float ground = terrain.SampleHeight((a + c + d) / 3f) + tY;
                if (ClipToBand(a, c, d, ground + LowBand, ground + HighBand, out Rect area))
                    yield return (owner, area);
            }
        }
    }

    /// <summary>Phan tam giac nam trong dai do cao [lo, hi]; tra ve hinh chu nhat XZ bao phan do.</summary>
    private static bool ClipToBand(Vector3 a, Vector3 b, Vector3 c, float lo, float hi, out Rect area)
    {
        float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
        bool any = false;

        void Add(Vector3 p)
        {
            any = true;
            minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
            minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
        }

        void Edge(Vector3 p, Vector3 q)
        {
            if (p.y >= lo && p.y <= hi)
                Add(p);
            foreach (float y in new[] { lo, hi })
                if ((p.y - y) * (q.y - y) < 0f)
                    Add(Vector3.Lerp(p, q, (y - p.y) / (q.y - p.y)));
        }

        Edge(a, b);
        Edge(b, c);
        Edge(c, a);

        area = any ? Rect.MinMaxRect(minX, minZ, maxX, maxZ) : default;
        return any;
    }

    /// <summary>Ten de bao cao: toi da 3 cap tu goc scene (vd CHO/04_Market_Vendors/Flower Stall).</summary>
    private static string Owner(Transform t)
    {
        var chain = new List<string>();
        for (var x = t; x != null; x = x.parent)
            chain.Add(x.name);
        chain.Reverse();
        return string.Join("/", chain.Take(3));
    }

    /// <summary>
    /// Anh kiem tra tuyen: xam = co, vang = duong trong, do = duong bi vat the chiem,
    /// xanh la = tuyen di, xanh duong = diem dung. Bac o tren anh.
    /// </summary>
    public void SaveRouteImage(string file, IList<Vector3> route, IList<Vector3> stops)
    {
        const int scale = 2;
        var tex = new Texture2D(width * scale, height * scale, TextureFormat.RGB24, false);
        var grass = new Color(0.25f, 0.3f, 0.25f);
        var free = new Color(0.95f, 0.8f, 0.3f);
        var blocked = new Color(0.85f, 0.2f, 0.2f);
        for (int x = 0; x < width; x++)
        for (int z = 0; z < height; z++)
        {
            var col = !road[x, z] ? grass : walkable[x, z] ? free : blocked;
            for (int i = 0; i < scale; i++)
            for (int j = 0; j < scale; j++)
                tex.SetPixel(x * scale + i, z * scale + j, col);
        }

        void Dot(Vector3 p, Color c, int r)
        {
            var cc = ToCell(p);
            for (int i = -r; i <= r; i++)
            for (int j = -r; j <= r; j++)
            {
                int px = cc.x * scale + i, pz = cc.y * scale + j;
                if (px >= 0 && pz >= 0 && px < tex.width && pz < tex.height)
                    tex.SetPixel(px, pz, c);
            }
        }

        if (route != null && route.Count > 1)
            for (int k = 0; k < route.Count; k++)
            {
                Vector3 a = route[k], b = route[(k + 1) % route.Count];
                int n = Mathf.CeilToInt(Vector3.Distance(a, b) / cell * 2f) + 1;
                for (int i = 0; i <= n; i++)
                    Dot(Vector3.Lerp(a, b, (float)i / n), Color.green, 0);
            }
        if (stops != null)
            foreach (var st in stops)
                Dot(st, Color.blue, 3);

        tex.Apply();
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
        System.IO.File.WriteAllBytes(file, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    // ------------------------------------------------------------------ toa do

    /// <summary>Xuat luoi cho MarketWalkMap (chay trong game): 0 ngoai duong, 1 duong bi chiem, 2 duong trong. Chi so = z * width + x.</summary>
    public byte[] ExportCells(out Vector3 gridOrigin, out float cellSize, out int w, out int h)
    {
        gridOrigin = origin;
        cellSize = cell;
        w = width;
        h = height;
        var data = new byte[width * height];
        for (int z = 0; z < height; z++)
        for (int x = 0; x < width; x++)
            data[z * width + x] = (byte)(walkable[x, z] ? 2 : road[x, z] ? 1 : 0);
        return data;
    }

    private Vector2Int ToCell(Vector3 p)
    {
        return new Vector2Int(Mathf.FloorToInt((p.x - origin.x) / cell), Mathf.FloorToInt((p.z - origin.z) / cell));
    }

    public Vector3 ToWorld(Vector2Int c)
    {
        var p = new Vector3(origin.x + (c.x + 0.5f) * cell, 0f, origin.z + (c.y + 0.5f) * cell);
        p.y = terrain.SampleHeight(p) + origin.y;
        return p;
    }

    private bool InBounds(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < width && c.y < height;

    public bool IsWalkable(Vector3 p)
    {
        var c = ToCell(p);
        return InBounds(c) && walkable[c.x, c.y];
    }

    /// <summary>Diem p nam tren duong son (ke ca cho dang bi vat chiem).</summary>
    public bool IsRoad(Vector3 p)
    {
        var c = ToCell(p);
        return InBounds(c) && road[c.x, c.y];
    }

    /// <summary>O duong trong gan diem p nhat; khong co thi lay o duong (bi chiem) gan nhat.</summary>
    public bool NearestWalkable(Vector3 p, float maxDistance, out Vector3 result)
    {
        return NearestCell(p, maxDistance, walkable, out result) || NearestCell(p, maxDistance, road, out result);
    }

    /// <summary>
    /// Nhu NearestWalkable nhung lui vao trong duong: o trong gan p nhat ma cach mep it nhat minEdge met
    /// (duong hep hon thi lay o xa mep nhat trong vung). Dung cho diem dung truoc gian hang.
    /// </summary>
    public bool NearestWalkableInside(Vector3 p, float maxDistance, float minEdge, out Vector3 result)
    {
        if (!NearestWalkable(p, maxDistance, out result))
            return false;

        var dist = EdgeDistance();
        var start = ToCell(result);
        int r = Mathf.CeilToInt((minEdge + 1f) / cell);
        float need = minEdge / cell;
        Vector2Int best = start;
        float bestScore = float.MaxValue;
        for (int dx = -r; dx <= r; dx++)
        for (int dz = -r; dz <= r; dz++)
        {
            var c = new Vector2Int(start.x + dx, start.y + dz);
            if (!InBounds(c) || !walkable[c.x, c.y])
                continue;
            // uu tien du xa mep, roi gan diem ban dau
            float score = Mathf.Max(0f, need - dist[c.x, c.y]) * 100f + (c - start).magnitude;
            if (score < bestScore)
            {
                bestScore = score;
                best = c;
            }
        }

        result = ToWorld(best);
        return true;
    }

    /// <summary>Khoang cach (so o, chamfer 1 / 1.414) tu moi o duong toi o ngoai duong gan nhat.</summary>
    private float[,] EdgeDistance()
    {
        if (edgeDist != null)
            return edgeDist;

        var d = new float[width, height];
        const float big = 1e6f;
        for (int x = 0; x < width; x++)
        for (int z = 0; z < height; z++)
            d[x, z] = road[x, z] ? big : 0f;

        float At(int x, int z) => x < 0 || z < 0 || x >= width || z >= height ? 0f : d[x, z];
        for (int z = 0; z < height; z++)
        for (int x = 0; x < width; x++)
        {
            if (d[x, z] == 0f) continue;
            d[x, z] = Mathf.Min(d[x, z], At(x - 1, z) + 1f, At(x, z - 1) + 1f,
                Mathf.Min(At(x - 1, z - 1), At(x + 1, z - 1)) + 1.4142f);
        }
        for (int z = height - 1; z >= 0; z--)
        for (int x = width - 1; x >= 0; x--)
        {
            if (d[x, z] == 0f) continue;
            d[x, z] = Mathf.Min(d[x, z], At(x + 1, z) + 1f, At(x, z + 1) + 1f,
                Mathf.Min(At(x + 1, z + 1), At(x - 1, z + 1)) + 1.4142f);
        }

        edgeDist = d;
        return d;
    }

    private bool NearestCell(Vector3 p, float maxDistance, bool[,] mask, out Vector3 result)
    {
        var start = ToCell(p);
        int maxR = Mathf.CeilToInt(maxDistance / cell);
        Vector2Int best = default;
        float bestDist = float.MaxValue;

        for (int r = 0; r <= maxR; r++)
        {
            for (int dx = -r; dx <= r; dx++)
            for (int dz = -r; dz <= r; dz++)
            {
                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r)
                    continue;
                var c = new Vector2Int(start.x + dx, start.y + dz);
                if (!InBounds(c) || !mask[c.x, c.y])
                    continue;
                float d = (c - start).sqrMagnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = c;
                }
            }

            if (bestDist < float.MaxValue)
            {
                result = ToWorld(best);
                return true;
            }
        }

        result = p;
        return false;
    }

    // ------------------------------------------------------------------ tim duong

    /// <summary>A* 8 huong chi tren o duong (o bi chiem ton BlockedCost), tra ve cac diem re da rut gon (bo diem dau).</summary>
    public List<Vector3> FindPath(Vector3 from, Vector3 to)
    {
        var s = ToCell(from);
        var t = ToCell(to);
        if (!InBounds(s) || !InBounds(t) || !road[s.x, s.y] || !road[t.x, t.y])
            return null;

        var dist = EdgeDistance();
        var cameFrom = new Dictionary<Vector2Int, Vector2Int>();
        var g = new Dictionary<Vector2Int, float> { [s] = 0f };
        var open = new SortedSet<(float f, int id, Vector2Int c)>(
            Comparer<(float f, int id, Vector2Int c)>.Create((a, b) =>
                a.f != b.f ? a.f.CompareTo(b.f) : a.id.CompareTo(b.id)));
        int ids = 0;
        open.Add((Heuristic(s, t), ids++, s));
        var closed = new HashSet<Vector2Int>();

        while (open.Count > 0)
        {
            var current = open.Min;
            open.Remove(current);
            var c = current.c;
            if (c == t)
                return Simplify(Reconstruct(cameFrom, c));
            if (!closed.Add(c))
                continue;

            for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
            {
                if (dx == 0 && dz == 0)
                    continue;
                var n = new Vector2Int(c.x + dx, c.y + dz);
                if (!InBounds(n) || !road[n.x, n.y] || closed.Contains(n))
                    continue;
                if (dx != 0 && dz != 0 && (!road[c.x + dx, c.y] || !road[c.x, c.y + dz]))
                    continue; // khong lach cheo ra ngoai mep duong

                float step = dx != 0 && dz != 0 ? 1.4142f : 1f;
                if (!walkable[n.x, n.y])
                    step *= BlockedCost;
                float e = Mathf.Max(1f, dist[n.x, n.y]);
                step *= 1f + EdgeCost / (e * e);
                float cost = g[c] + step;
                if (g.TryGetValue(n, out float old) && cost >= old)
                    continue;
                g[n] = cost;
                cameFrom[n] = c;
                open.Add((cost + Heuristic(n, t), ids++, n));
            }
        }

        return null;
    }

    private static float Heuristic(Vector2Int a, Vector2Int b)
    {
        int dx = Mathf.Abs(a.x - b.x), dz = Mathf.Abs(a.y - b.y);
        return Mathf.Max(dx, dz) + 0.4142f * Mathf.Min(dx, dz);
    }

    private static List<Vector2Int> Reconstruct(Dictionary<Vector2Int, Vector2Int> cameFrom, Vector2Int c)
    {
        var path = new List<Vector2Int> { c };
        while (cameFrom.TryGetValue(c, out c))
            path.Add(c);
        path.Reverse();
        return path;
    }

    /// <summary>Giu lai diem re: bo cac diem giua neu tu diem truoc nhin thang toi diem sau ma van tren dat.</summary>
    private List<Vector3> Simplify(List<Vector2Int> cells)
    {
        var onPath = new HashSet<Vector2Int>(cells);
        var result = new List<Vector3>();
        int anchor = 0;
        for (int i = 2; i < cells.Count; i++)
        {
            if (!ClearLine(cells[anchor], cells[i], onPath))
            {
                result.Add(ToWorld(cells[i - 1]));
                anchor = i - 1;
            }
        }

        if (cells.Count > 1)
            result.Add(ToWorld(cells[cells.Count - 1]));
        return result;
    }

    /// <summary>
    /// Doan thang giua 2 o: tam phai tren o duong trong (hoac o bi chiem ma duong goc da di qua),
    /// hai ben (be ngang nguoi) phai van tren duong.
    /// </summary>
    private bool ClearLine(Vector2Int a, Vector2Int b, HashSet<Vector2Int> onPath)
    {
        var dist = EdgeDistance();
        float keep = KeepCenterRatio * Mathf.Min(dist[a.x, a.y], dist[b.x, b.y]);
        Vector2 pa = a, pb = b;
        float len = Vector2.Distance(pa, pb);
        int steps = Mathf.CeilToInt(len * 3f);
        Vector2 dir = len > 0.001f ? (pb - pa) / len : Vector2.zero;
        Vector2 side = new Vector2(-dir.y, dir.x) * (AgentRadius / cell);

        for (int i = 0; i <= steps; i++)
        {
            Vector2 p = Vector2.Lerp(pa, pb, steps == 0 ? 0f : (float)i / steps);
            var center = new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y));
            if (!InBounds(center) || !road[center.x, center.y] ||
                (!walkable[center.x, center.y] && !onPath.Contains(center)) ||
                dist[center.x, center.y] < keep)
                return false;

            foreach (var q in new[] { p + side, p - side })
            {
                var c = new Vector2Int(Mathf.RoundToInt(q.x), Mathf.RoundToInt(q.y));
                if (!InBounds(c) || !road[c.x, c.y])
                    return false;
            }
        }

        return true;
    }
}
