using System.Collections.Generic;
using UnityEngine.Animations;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

public sealed partial class LukangMaze
{
    private const int StreetSize = 9;
    private const float StreetCell = 4f;
    private const float StreetEdge = StreetSize * StreetCell / 2;
    private const float GateWidth = 3.05f;
    private static readonly Vector2Int EntryCell = new(4, 0);
    private static readonly Vector2Int DepartureCell = new(4, 8);
    private static readonly Vector2Int[] PlazaDirections = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };
    private static readonly Vector2Int[,] FoodLots =
    {
        { new(0, 1), new(1, 3), new(0, 5), new(2, 2) },
        { new(8, 2), new(7, 4), new(6, 1), new(8, 5) },
        { new(1, 7), new(6, 8), new(2, 6), new(7, 7) }
    };

    private readonly bool[,,] streets = new bool[StreetSize, StreetSize, 4];
    private readonly bool[,,] bottlenecks = new bool[StreetSize, StreetSize, 4];
    private readonly bool[] foundFoods = new bool[Foods.Length];
    private readonly Transform[] squareStalls = new Transform[Foods.Length];
    private readonly ParticleSystem[] stallScents = new ParticleSystem[Foods.Length];
    private readonly Vector2Int[] foodCells = new Vector2Int[Foods.Length];
    private readonly int[] previousLots = { -1, -1, -1 };
    private readonly List<StreetPerson> streetPeople = new();
    private readonly List<AlleyDoor> alleyDoors = new();
    private readonly AlleyDoor[,,] streetDoors = new AlleyDoor[StreetSize, StreetSize, 4];
    private readonly RaycastHit[] streetPathHits = new RaycastHit[12];
    private const float CrowdClearance = .68f;
    private const float PedestrianYieldDistance = 1.55f;
    private readonly Dictionary<string, Material> avatarMaterials = new();
    private static readonly string[] AvatarNames =
    {
        "Mei", "Kenji", "Olivia", "Ethan", "Leo", "Hannah", "Emma", "Carlos",
        "Mia", "Noah", "Aisha", "Ryan", "Luca", "Andre", "Priya", "Arjun"
    };
    private static readonly Color[] ClothingTints =
    {
        new(.98f, .77f, .90f), new(.88f, .94f, 1f), new(.86f, .70f, .95f), new(.96f, .88f, .74f),
        new(.73f, .88f, 1f), new(.91f, .94f, .88f), new(.66f, .85f, 1f), new(1f, .88f, .70f),
        new(.78f, 1f, .86f), new(1f, .78f, .75f), new(.86f, .79f, 1f), new(.93f, 1f, .75f),
        new(1f, .75f, .59f), new(.70f, .92f, 1f), new(1f, .84f, .92f), new(.82f, 1f, .98f)
    };
    private string[] streetRoster;
    private static readonly Color AromaGold = new(1f, .79f, .38f, .72f);
    private readonly Font[] signFonts = new Font[3];
    private readonly Material[] signLettering = new Material[3];
    private Material signIvory;
    private Material signIndigo;
    private Material signOxblood;
    private static readonly string[] ShopNames = { "泉發茶行", "瑞春餅舖", "永興木器", "錦成布莊", "和芳香舖", "建順竹器" };
    private GameObject exitDoor;
    private bool enteredStreet;
    private bool squareReady;
    private int foodCount;
    private Vector3 hintPoint;
    private string hintSpeech, hintName;
    private ParticleSystem scentTrail;
    private float scentPulse;
    private Vector3 scentTarget;
    private int scentFood;

    private sealed class StreetPerson
    {
        public Transform Root, Hips;
        public Vector3 RestHips;
        public Vector2Int Cell, PreviousCell, NextCell;
        public Vector3 Destination;
        public float Pace, Stride, Pause, YieldTime;
        public string Name;
        public PlayableGraph Graph;
        public AnimationMixerPlayable Mixer;
        public AnimationClipPlayable Idle, Walk;
        public double IdleTime, WalkTime;
    }

    private sealed class AlleyDoor
    {
        public Transform Frame, Hinge, SecondHinge;
        public string ShopName;
        public float OpenAngle;
    }

    private void BuildSquareWorld()
    {
        world = Group("鹿港老街・方形迷宮", transform);
        InitializeStreetAppearance(48);
        signIvory = Paint("暖白搪瓷", new Color(.91f, .79f, .58f));
        signIndigo = Paint("靛染帆布", new Color(.10f, .20f, .30f));
        signOxblood = Paint("暗紅漆木", new Color(.43f, .078f, .05f));
        MakeSignFont(0, "DFKai-SB", "Kaiti TC", "Microsoft JhengHei");
        MakeSignFont(1, "PMingLiU", "Songti TC", "Microsoft JhengHei");
        MakeSignFont(2, "Microsoft JhengHei", "PingFang TC", "Noto Sans CJK TC");
        Font.textureRebuilt += RefreshSignAtlas;
        BuildStreetGraph();
        DrawStreetWalls();
        BuildStreetGates();
        BuildPlaza();
        BuildSquareMasonry();
        BuildStreetPeople();
        for (int i = 0; i < Foods.Length; i++)
        {
            squareStalls[i] = BuildFoodStall(world, i, Vector3.zero);
            StreetSign(squareStalls[i], Foods[i], new Vector3(-.26f, 1.75f, 0), -90, 1.17f, style: i + 1);
            StreetSign(squareStalls[i], Foods[i], new Vector3(.22f, 1.75f, 0), 90, 1.17f, style: i + 1);
            var stand = squareStalls[i];
            Box(stand, "布棚", new Vector3(0, 2.02f, 0), new Vector3(.98f, .08f, 1.67f), i == 1 ? jade : red);
            foreach (float side in new[] { -1f, 1f })
                Box(stand, "棚架", new Vector3(.25f, 1.48f, side * .64f), new Vector3(.055f, 1.03f, .055f), wood);
            stallScents[i] = StreetAroma(stand, new Vector3(-.18f, 1.46f, 0), 90, 30);
        }
        BuildScentTrail();
        BuildWalker();
        RestartSquare();
        squareReady = true;
    }

    private void MakeSignFont(int index, params string[] families)
    {
        signFonts[index] = Font.CreateDynamicFontFromOSFont(families, 72);
        signLettering[index] = new Material(Resources.Load<Shader>("LukangWorldLetters"));
        RefreshSignAtlas(signFonts[index]);
    }

    private void RefreshSignAtlas(Font font)
    {
        for (int i = 0; i < signFonts.Length; i++)
            if (font == signFonts[i])
                signLettering[i].mainTexture = font.material.mainTexture;
    }

    private void OnDestroy()
    {
        Font.textureRebuilt -= RefreshSignAtlas;
        foreach (var person in streetPeople)
            if (person.Graph.IsValid()) person.Graph.Destroy();
        foreach (Material material in avatarMaterials.Values)
            Destroy(material);
        foreach (Mesh mesh in squareWallMeshes)
            Destroy(mesh);
        if (squareBrickMaterial != null) Destroy(squareBrickMaterial);
        for (int i = 0; i < signFonts.Length; i++)
        {
            if (signLettering[i] != null) Destroy(signLettering[i]);
            if (signFonts[i] != null) Destroy(signFonts[i]);
        }
    }

    private static bool OnGrid(Vector2Int cell) =>
        cell.x >= 0 && cell.x < StreetSize && cell.y >= 0 && cell.y < StreetSize;

    private static bool InPlaza(Vector2Int cell) =>
        cell.x >= 3 && cell.x <= 5 && cell.y >= 3 && cell.y <= 5;

    private static Vector3 CellCenter(Vector2Int cell) =>
        new((cell.x - 4) * StreetCell, 0, (cell.y - 4) * StreetCell);

    private Vector2Int PlayerCell()
    {
        Vector3 p = world.InverseTransformPoint(rider.transform.position);
        return new Vector2Int(Mathf.Clamp(Mathf.RoundToInt(p.x / StreetCell) + 4, 0, StreetSize - 1),
            Mathf.Clamp(Mathf.RoundToInt(p.z / StreetCell) + 4, 0, StreetSize - 1));
    }

    private void OpenStreet(Vector2Int cell, int direction, bool narrow)
    {
        Vector2Int next = cell + PlazaDirections[direction];
        int opposite = (direction + 2) % 4;
        streets[cell.x, cell.y, direction] = streets[next.x, next.y, opposite] = true;
        bottlenecks[cell.x, cell.y, direction] = bottlenecks[next.x, next.y, opposite] = narrow;
    }

    private void BuildStreetGraph()
    {
        var random = new System.Random(1847);
        var seen = new bool[StreetSize, StreetSize];
        var trail = new Stack<Vector2Int>();
        var choices = new List<int>(4);
        trail.Push(EntryCell);
        seen[EntryCell.x, EntryCell.y] = true;
        while (trail.Count > 0)
        {
            Vector2Int cell = trail.Peek();
            choices.Clear();
            for (int direction = 0; direction < 4; direction++)
            {
                Vector2Int candidate = cell + PlazaDirections[direction];
                if (OnGrid(candidate) && !seen[candidate.x, candidate.y]) choices.Add(direction);
            }
            if (choices.Count == 0)
            {
                trail.Pop();
                continue;
            }
            int selected = choices[random.Next(choices.Count)];
            OpenStreet(cell, selected, !InPlaza(cell) && random.Next(3) != 0);
            Vector2Int next = cell + PlazaDirections[selected];
            seen[next.x, next.y] = true;
            trail.Push(next);
        }

        for (int x = 0; x < StreetSize; x++)
        for (int y = 0; y < StreetSize; y++)
        for (int direction = 0; direction < 2; direction++)
        {
            Vector2Int cell = new(x, y);
            Vector2Int next = cell + PlazaDirections[direction];
            if (OnGrid(next) && ((InPlaza(cell) && InPlaza(next)) ||
                (!streets[x, y, direction] && random.Next(7) == 0)))
                OpenStreet(cell, direction, false);
        }
    }

    private void DrawStreetWalls()
    {
        for (int x = 0; x < StreetSize; x++)
        for (int y = 0; y < StreetSize; y++)
        {
            Vector2Int cell = new(x, y);
            Vector3 center = CellCenter(cell);
            DrawStreetEdge(cell, 0, center);
            DrawStreetEdge(cell, 1, center);
            if (x == 0) DrawStreetEdge(cell, 2, center);
            if (y == 0) DrawStreetEdge(cell, 3, center);
        }
    }

    private void DrawStreetEdge(Vector2Int cell, int direction, Vector3 center)
    {
        bool entrance = cell == EntryCell && direction == 3;
        bool departure = cell == DepartureCell && direction == 1;
        bool connected = streets[cell.x, cell.y, direction];
        Vector2Int next = cell + PlazaDirections[direction];
        bool woodenGate = connected && !InPlaza(cell) && !InPlaza(next) &&
            (cell.x * 7 + cell.y * 11 + direction * 5) % 13 == 0;
        if (connected && !bottlenecks[cell.x, cell.y, direction] && !woodenGate) return;
        Vector2Int axis = PlazaDirections[direction];
        Vector3 normal = new(axis.x, 0, axis.y);
        Vector3 midpoint = center + normal * StreetCell / 2;
        float yaw = axis.x == 0 ? 0 : 90;
        Vector3 tangent = Quaternion.Euler(0, yaw, 0) * Vector3.right;
        if (entrance || departure || connected)
        {
            float opening = entrance || departure ? GateWidth : woodenGate ? 1.42f : 1.10f;
            float length = (StreetCell - opening) / 2;
            float shift = (opening + length) / 2;
            float depth = entrance || departure ? .28f : .74f;
            AddSquareWall(midpoint - tangent * shift, length, yaw, depth);
            AddSquareWall(midpoint + tangent * shift, length, yaw, depth);
            if (woodenGate)
                BuildAlleyDoor(cell, direction, midpoint, yaw, opening);
            return;
        }
        AddSquareWall(midpoint, StreetCell, yaw);
        float facing = Quaternion.LookRotation(-normal).eulerAngles.y;
        bool plazaFront = InPlaza(cell) || InPlaza(cell + axis);
        int frontage = (cell.x * 7 + cell.y * 11 + direction * 3) % 5;
        int shop = (cell.x * 13 + cell.y * 5 + direction) % ShopNames.Length;
        BuildStreetFront(midpoint - normal * .16f, facing, frontage, shop);
        if (OnGrid(cell + axis))
            BuildStreetFront(midpoint + normal * .16f, facing + 180, (frontage + 2) % 5, (shop + 3) % ShopNames.Length);
        if (plazaFront || frontage == 0)
            BuildTownhouseUpper(midpoint, facing);
    }

    private void BuildAlleyDoor(Vector2Int cell, int direction, Vector3 position, float yaw, float opening)
    {
        Transform frame = Group("可開的巷門", world, position);
        frame.localRotation = Quaternion.Euler(0, yaw, 0);
        AlleyDoor door = BuildHingedDoor(frame, opening);
        Vector2Int next = cell + PlazaDirections[direction];
        streetDoors[cell.x, cell.y, direction] = streetDoors[next.x, next.y, (direction + 2) % 4] = door;
    }

    private AlleyDoor BuildHingedDoor(Transform frame, float opening, string shopName = null)
    {
        foreach (float side in new[] { -1f, 1f })
            Box(frame, "門框", new Vector3(side * (opening / 2 - .033f), 1.10f, 0),
                new Vector3(.073f, 2.2f, .22f), trim, true);
        Box(frame, "門楣", new Vector3(0, 2.22f, 0), new Vector3(opening, .14f, .27f), trim);
        float inside = opening - .16f;
        float leaf = shopName == null ? inside : (inside - .022f) / 2;
        var door = new AlleyDoor
        {
            Frame = frame, ShopName = shopName,
            Hinge = BuildDoorLeaf(frame, -inside / 2, 1, leaf),
            SecondHinge = shopName == null ? null : BuildDoorLeaf(frame, inside / 2, -1, leaf)
        };
        alleyDoors.Add(door);
        return door;
    }

    private Transform BuildDoorLeaf(Transform frame, float x, float inward, float leaf)
    {
        Transform hinge = Group("木門轉軸", frame, new Vector3(x, 0, 0));
        Box(hinge, "木門", new Vector3(inward * leaf / 2, 1.05f, 0), new Vector3(leaf, 2.06f, .10f), wood, true);
        foreach (float y in new[] { .46f, 1.62f })
            Box(hinge, "門板橫檔", new Vector3(inward * leaf / 2, y, .056f), new Vector3(leaf - .06f, .09f, .031f), trim);
        int boards = Mathf.CeilToInt(leaf / .18f);
        for (int i = 1; i < boards; i++)
            Box(hinge, "門板拼縫", new Vector3(inward * leaf * i / boards, 1.05f, .054f), new Vector3(.014f, 1.99f, .014f), trim);
        Shape(hinge, "門環", PrimitiveType.Sphere, new Vector3(inward * (leaf - .14f), 1.12f, .081f),
            new Vector3(.083f, .083f, .062f), brass);
        Shape(hinge, "反面門環", PrimitiveType.Sphere, new Vector3(inward * (leaf - .14f), 1.12f, -.081f),
            new Vector3(.083f, .083f, .062f), brass);
        return hinge;
    }

    private void BuildStreetFront(Vector3 position, float facing, int variant, int shop)
    {
        Transform front = Group("街屋店面", world, position);
        front.localRotation = Quaternion.Euler(0, facing, 0);
        if (variant == 4)
        {
            Box(front, "石雕窗框", new Vector3(0, 1.49f, .037f), new Vector3(.90f, .78f, .09f), plaster);
            Box(front, "深色窗底", new Vector3(0, 1.49f, .09f), new Vector3(.76f, .62f, .038f), trim);
            for (int i = -2; i <= 2; i++)
                Box(front, "直窗櫺", new Vector3(i * .12f, 1.49f, .12f), new Vector3(.04f, .61f, .046f), wood);
            return;
        }

        const float storefrontDepth = .93f;
        const float storefrontWidth = 1.48f;
        bool residence = variant == 3;
        string shopName = residence ? "民宅木門" : ShopNames[shop];
        Transform shopDoor = Group(shopName + "店門", front, Vector3.forward * storefrontDepth);
        BuildHingedDoor(shopDoor, storefrontWidth, shopName);
        if (!residence)
            StreetSign(shopDoor, shopName, new Vector3(0, 2.42f, .13f), 0, 1.31f, style: shop % 3 + 1);
        Box(front, "木簷", new Vector3(0, 2.68f, .49f), new Vector3(1.71f, .12f, 1.24f), dark)
            .transform.localRotation = Quaternion.Euler(12, 0, 0);
        foreach (float side in new[] { -1f, 1f })
        {
            Box(front, "店內側牆", new Vector3(side * .77f, 1.22f, .47f), new Vector3(.13f, 2.44f, .96f), wood, true);
            Box(shopDoor, "門聯", new Vector3(side * .75f, 1.36f, .124f), new Vector3(.063f, .89f, .017f), signOxblood);
        }
        Box(front, "店內地板", new Vector3(0, -.019f, .47f), new Vector3(1.43f, .03f, .95f), trim);
        if (residence)
        {
            Box(front, "玄關矮櫃", new Vector3(0, .28f, .16f), new Vector3(.87f, .56f, .32f), wood);
            Shape(front, "玄關陶罐", PrimitiveType.Sphere, new Vector3(.24f, .69f, .18f), new Vector3(.19f, .25f, .18f), jade);
            return;
        }
        BuildShopDisplay(front, shop);
        if (variant == 0)
        {
            Lantern(front, new Vector3(.97f, 2.13f, .22f));
            Pot(front, new Vector3(-.94f, 0, .23f));
            return;
        }

        Box(front, "店前矮木台", new Vector3(.98f, .32f, .20f), new Vector3(.49f, .64f, .37f), wood, true);
        Shape(front, "陶甕", PrimitiveType.Sphere, new Vector3(.98f, .77f, .22f),
            new Vector3(.33f, .31f, .32f), variant == 1 ? jade : signOxblood);
        Shape(front, "陶甕口", PrimitiveType.Cylinder, new Vector3(.98f, .92f, .22f),
            new Vector3(.18f, .047f, .18f), trim);
    }

    private void BuildShopDisplay(Transform front, int shop)
    {
        var random = new System.Random(Mathf.RoundToInt(front.localPosition.x * 1300 + front.localPosition.z * 710)
            + Mathf.RoundToInt(front.localEulerAngles.y) * 353);
        float shelfHeight = shop switch { 0 => .75f, 1 => .89f, 2 => .53f, 3 => 1.30f, 4 => .69f, _ => .52f };
        Box(front, "????", new Vector3(0, shelfHeight, .155f), new Vector3(1.33f, .065f, .29f), trim);
        if (shop == 0 || shop == 4)
            Box(front, "????", new Vector3(0, 1.24f, .15f), new Vector3(1.33f, .06f, .28f), wood);

        for (int item = 0; item < 5; item++)
        {
            float x = (item - 2) * .231f + (float)(random.NextDouble() - .5) * .044f;
            var at = new Vector3(x, shelfHeight + .038f, .16f);
            Material color = ((item + random.Next(3)) % 3) switch { 0 => jade, 1 => signOxblood, _ => signIvory };
            switch (shop)
            {
                case 0:
                    Shape(front, "????", PrimitiveType.Sphere, at + Vector3.up * .105f,
                        new Vector3(.18f, .218f, .17f), color);
                    Shape(front, "???", PrimitiveType.Cylinder, at + Vector3.up * .213f,
                        new Vector3(.106f, .018f, .106f), trim);
                    Box(front, "?????", new Vector3(x, 1.32f, .15f), new Vector3(.165f, .105f, .15f), signIvory);
                    break;
                case 1:
                    Shape(front, "?????", PrimitiveType.Cylinder, at, new Vector3(.21f, .017f, .20f), signIvory);
                    for (int piece = 0; piece < 3; piece++)
                        Shape(front, "????", PrimitiveType.Sphere,
                            at + new Vector3((piece - 1) * .055f, .045f, piece == 1 ? .056f : -.02f),
                            new Vector3(.084f, .048f, .104f), item % 2 == 0 ? brass : wood);
                    if (item % 2 == 0)
                        Box(front, "????", new Vector3(x, .57f, .14f), new Vector3(.22f, .18f, .21f), signOxblood);
                    break;
                case 2:
                    if (item % 2 == 0)
                    {
                        Box(front, "?????", at + Vector3.up * .035f, new Vector3(.145f, .07f, .15f), trim);
                        Shape(front, "????", PrimitiveType.Sphere, at + Vector3.up * .22f,
                            new Vector3(.12f, .32f, .095f), wood);
                        Shape(front, "????", PrimitiveType.Sphere, at + new Vector3(0, .25f, .052f),
                            new Vector3(.066f, .07f, .044f), brass);
                    }
                    else
                        Box(front, "????", at + Vector3.up * .084f, new Vector3(.195f, .167f, .17f), wood);
                    break;
                case 3:
                    Box(front, "????", at + new Vector3(0, -.27f, .13f),
                        new Vector3(.175f, .54f, .022f), color);
                    for (int fold = 0; fold < 3; fold++)
                        Box(front, "????", new Vector3(x, .52f + fold * .048f, .17f),
                            new Vector3(.185f, .045f, .205f), fold % 2 == 0 ? color : fabric);
                    break;
                case 4:
                    var bundle = Shape(front, "????", PrimitiveType.Cylinder, at + Vector3.up * .16f,
                        new Vector3(.075f, .16f, .073f), wood);
                    bundle.transform.localRotation = Quaternion.Euler(5, 0, (item - 2) * 3);
                    Shape(front, "????", PrimitiveType.Cylinder, at + Vector3.up * .075f,
                        new Vector3(.083f, .048f, .08f), signOxblood);
                    Box(front, "??????", new Vector3(x, 1.31f, .13f),
                        new Vector3(.145f, .076f, .205f), item % 2 == 0 ? signOxblood : signIvory);
                    break;
                default:
                    Shape(front, "????", PrimitiveType.Cylinder, at + Vector3.up * .058f,
                        new Vector3(.207f, .08f, .209f), brass);
                    Shape(front, "????", PrimitiveType.Cylinder, at + Vector3.up * .138f,
                        new Vector3(.15f, .005f, .15f), wood);
                    for (int rib = -2; rib <= 2; rib++)
                        Box(front, "????", at + new Vector3(rib * .028f, .145f, 0),
                            new Vector3(.012f, .012f, .149f), brass);
                    break;
            }
        }
    }

    private void BuildTownhouseUpper(Vector3 position, float facing)
    {
        Transform house = Group("閩南街屋・灰瓦木窗", world, position);
        house.localRotation = Quaternion.Euler(0, facing, 0);
        Box(house, "山牆", new Vector3(0, 3.31f, 0), new Vector3(3.37f, .95f, .25f), plaster);
        foreach (float center in new[] { -.77f, .77f })
        {
            Box(house, "窗櫺外框", new Vector3(center, 3.27f, .15f), new Vector3(.66f, .56f, .075f), dark);
            Box(house, "窗板", new Vector3(center, 3.27f, .19f), new Vector3(.51f, .43f, .04f), jade);
            for (int slat = -2; slat <= 2; slat++)
                Box(house, "窗格", new Vector3(center + slat * .08f, 3.27f, .222f),
                    new Vector3(.037f, .44f, .026f), wood);
            Box(house, "石窗臺", new Vector3(center, 2.98f, .18f), new Vector3(.78f, .069f, .18f), plaster);
        }

        foreach (float side in new[] { -1f, 1f })
        {
            Transform eave = Group("灰瓦斜簷", house, new Vector3(0, 3.79f, side * .23f));
            eave.localRotation = Quaternion.Euler(side * 17, 0, 0);
            Box(eave, "瓦面", Vector3.zero, new Vector3(3.72f, .12f, .54f), dark);
            for (int tile = -4; tile <= 4; tile++)
                Box(eave, "瓦壟", new Vector3(tile * .39f, .065f, 0),
                    new Vector3(.07f, .045f, .54f), dark);
        }
        Box(house, "屋脊", new Vector3(0, 3.93f, 0), new Vector3(3.74f, .105f, .13f), trim);
    }

    private void BuildStreetGates()
    {
        StreetGate("鹿港老街・入口", -StreetEdge, 180);
        StreetGate("鹿港老街・出口", StreetEdge, 180);
        exitDoor = Box(world, "集齊後開啟的出口木閘", new Vector3(0, 1.2f, StreetEdge),
            new Vector3(GateWidth + .04f, 2.4f, .19f), wood, true);
        foreach (float side in new[] { -1f, 1f })
        {
            AddSquareWall(new Vector3(side * 1.72f, 0, -19.8f), 3.65f, 90);
            AddSquareWall(new Vector3(side * 1.72f, 0, 19.2f), 2.5f, 90);
        }
        AddSquareWall(new Vector3(0, 0, -21.63f), 3.6f);
    }

    private void StreetGate(string title, float z, float signYaw)
    {
        var gate = Group(title, world, new Vector3(0, 0, z));
        foreach (float side in new[] { -1f, 1f })
        {
            Box(gate, "街門門柱", new Vector3(side * 1.59f, 1.37f, 0),
                new Vector3(.33f, 2.74f, .43f), trim, true);
            Lantern(gate, new Vector3(side * 1.08f, 2.19f, -.21f));
        }
        Box(gate, "街門灰瓦", new Vector3(0, 3f, 0), new Vector3(3.79f, .15f, .76f), dark);
        StreetSign(gate, title, new Vector3(0, 2.68f, -.27f), signYaw, 2.43f);
    }

    private void StreetSign(Transform parent, string title, Vector3 position, float yaw, float width,
        bool post = false, int style = 0)
    {
        Transform sign = Group(title, parent, position);
        sign.localRotation = Quaternion.Euler(0, yaw, 0);
        float height = style == 3 ? .59f : .43f;
        Material board = style switch { 1 => signOxblood, 2 => signIvory, 3 => signIndigo, _ => trim };
        Material edge = style == 2 ? jade : brass;
        Box(sign, "招牌底板", Vector3.zero, new Vector3(width, height, .054f), board);
        foreach (float side in new[] { -1f, 1f })
        {
            Box(sign, "招牌邊條", new Vector3(0, side * (height / 2 - .022f), .029f),
                new Vector3(width - .042f, .013f, .012f), edge);
            if (style != 3)
                Box(sign, "招牌邊扣", new Vector3(side * (width / 2 - .026f), 0, .029f),
                    new Vector3(.014f, height - .052f, .012f), edge);
        }
        if (post)
            Box(sign, "指標木柱", new Vector3(width * .41f, -position.y / 2, -.07f),
                new Vector3(.09f, position.y, .10f), wood, true);
        int font = style == 2 ? 1 : style == 3 ? 2 : 0;
        SignText(sign, title, new Vector3(0, style == 3 ? .031f : 0, .041f),
            Mathf.Min(width / (title.Length * 11.8f), .038f), font,
            style == 2 ? new Color(.12f, .18f, .15f) : new Color(1f, .86f, .57f));
        if (style == 3)
            SignText(sign, "鹿 港", new Vector3(0, -.135f, .041f), .016f, 1, new Color(.85f, .91f, .83f));
    }

    private void SignText(Transform sign, string title, Vector3 position, float size, int font, Color color)
    {
        Transform face = Group("題字", sign, position);
        face.localRotation = Quaternion.Euler(0, 180, 0);
        var letters = face.gameObject.AddComponent<TextMesh>();
        letters.font = signFonts[font];
        letters.fontSize = 72;
        letters.characterSize = size;
        letters.anchor = TextAnchor.MiddleCenter;
        letters.alignment = TextAlignment.Center;
        letters.color = color;
        letters.text = title;
        face.GetComponent<MeshRenderer>().sharedMaterial = signLettering[font];
    }

    private void BuildPlaza()
    {
        Transform plaza = Group("瑤林街・半邊井廣場", world);
        Transform well = Group("半邊井", plaza, new Vector3(-1.28f, 0, .95f));
        Shape(well, "石井座", PrimitiveType.Cylinder, Vector3.up * .13f, new Vector3(1.67f, .13f, 1.67f), plaster, true);
        Material water = Paint("Well water", new Color(.09f, .19f, .18f));
        Shape(well, "井口深處", PrimitiveType.Cylinder, Vector3.up * .27f, new Vector3(1.19f, .016f, 1.19f), water);
        for (int i = 0; i < 12; i++)
        {
            float angle = i * 30;
            Vector3 at = Quaternion.Euler(0, angle, 0) * new Vector3(0, .46f, .66f);
            Box(well, "井口弧磚", at, new Vector3(.36f, .39f, .23f), plaster, true)
                .transform.localRotation = Quaternion.Euler(0, angle, 0);
        }
        AddSquareWall(well.localPosition + new Vector3(0, 0, .02f), 2.32f);
        Transform placard = Group("井旁解說牌", well, new Vector3(1.24f, 0, -.68f));
        placard.localRotation = Quaternion.Euler(0, 190, 0);
        Box(placard, "解說牌支架", Vector3.up * .50f, new Vector3(.07f, 1.0f, .08f), wood, true);
        Transform panel = Group("解說板", placard, Vector3.up * 1.07f);
        panel.localRotation = Quaternion.Euler(-21, 0, 0);
        Box(panel, "解說牌木框", Vector3.zero, new Vector3(.85f, .48f, .055f), trim);
        Box(panel, "解說牌底", Vector3.forward * .027f, new Vector3(.79f, .42f, .021f), signIvory);
        Color ink = new(.12f, .13f, .09f);
        SignText(panel, "瑤林街｜半邊井", new Vector3(0, .123f, .042f), .0115f, 0, ink);
        Box(panel, "解說分隔線", new Vector3(0, .061f, .043f), new Vector3(.65f, .004f, .004f), wood);
        SignText(panel, "井體跨於王宅圍牆下。\n牆內供宅戶用水，牆外開放\n鄰里汲水，見證昔日的共享用水。", new Vector3(0, -.051f, .042f), .0060f, 2, ink);
        StreetSign(plaza, "瑤林街", new Vector3(0, 2.19f, -4.55f), 180, 1.03f, true);
        StreetSign(plaza, "埔頭街", new Vector3(3.75f, 2.31f, 2.65f), -90, 1.27f, true);
        StreetSign(plaza, "金盛巷", new Vector3(-4.65f, 2.32f, -2.55f), 90, 1.28f, true);
        Pot(plaza, new Vector3(-2.12f, 0, -.25f));
        BuildHandcraftStand(plaza, new Vector3(4.77f, 0, -3.9f), "木雕・童玩");
        BuildHandcraftStand(plaza, new Vector3(-4.7f, 0, 3.8f), "糕餅・茶食");
        BuildPlazaBench(plaza, new Vector3(-2.65f, 0, -2.17f), 14);
        BuildPlazaBench(plaza, new Vector3(2.78f, 0, 3.52f), 90);
        Pot(plaza, new Vector3(4.4f, 0, 3.62f));
        Pot(plaza, new Vector3(-4.15f, 0, -3.58f));
    }

    private void BuildPlazaBench(Transform plaza, Vector3 position, float yaw)
    {
        Transform bench = Group("石腳木椅", plaza, position);
        bench.localRotation = Quaternion.Euler(0, yaw, 0);
        Box(bench, "座板", Vector3.up * .46f, new Vector3(1.35f, .09f, .34f), wood, true);
        foreach (float side in new[] { -1f, 1f })
            Box(bench, "石椅腳", new Vector3(side * .48f, .205f, 0), new Vector3(.17f, .41f, .28f), plaster, true);
    }

    private void BuildHandcraftStand(Transform root, Vector3 position, string title)
    {
        Transform booth = Group(title, root, position);
        Box(booth, "櫃檯", new Vector3(0, .48f, 0), new Vector3(1.52f, .96f, .62f), wood, true);
        bool bakery = title == "糕餅・茶食";
        for (int i = -3; i <= 3; i++)
            Box(booth, "帆布條", new Vector3(i * .25f, 2.03f, 0), new Vector3(.25f, .065f, .94f),
                i % 2 == 0 ? signIvory : bakery ? signOxblood : jade);
        for (int i = -1; i <= 1; i++)
        {
            float x = .46f * i;
            Shape(booth, "竹編托盤", PrimitiveType.Cylinder, new Vector3(x, 1.01f, 0),
                new Vector3(.29f, .045f, .31f), brass);
            for (int item = 0; item < 3; item++)
                Shape(booth, bakery ? "糕餅" : "彩色木陀螺", PrimitiveType.Sphere,
                    new Vector3(x + (item - 1) * .08f, 1.08f, (item % 2 - .5f) * .13f),
                    new Vector3(.083f, .09f, .103f), bakery ? signIvory : item == 1 ? jade : red);
        }
        int style = bakery ? 2 : 1;
        StreetSign(booth, title, new Vector3(0, 1.68f, -.38f), 180, 1.48f, style: style);
        StreetSign(booth, title, new Vector3(0, 1.68f, .38f), 0, 1.48f, style: style);
        if (bakery)
        {
            var vapor = StreetAroma(booth, new Vector3(0, 1.27f, -.2f), 0, 6);
            vapor.Play(false);
        }
    }

    private ParticleSystem StreetAroma(Transform source, Vector3 position, float yaw, float rate)
    {
        var vapor = Plume(source, position, yaw);
        var main = vapor.main;
        main.startSize = new ParticleSystem.MinMaxCurve(.30f, .63f);
        main.startColor = AromaGold;
        var emission = vapor.emission;
        emission.rateOverTime = rate;
        return vapor;
    }

    private void BuildStreetPeople()
    {
        streetRoster = (string[])AvatarNames.Clone();
        for (int i = streetRoster.Length - 1; i > 5; i--)
        {
            int j = Random.Range(5, i + 1);
            if (j == 5) j = 4;
            (streetRoster[i], streetRoster[j]) = (streetRoster[j], streetRoster[i]);
        }
        CreateStreetPerson(new Vector2Int(3, 3), "阿嬤", fabric, true);
        CreateStreetPerson(new Vector2Int(4, 5), "阿公", jade, true);
        CreateStreetPerson(new Vector2Int(5, 4), "阿嬤", red, true);
        CreateStreetPerson(new Vector2Int(3, 4), "阿公", plaster, true);
        Vector2Int firstTourist = new(4, 2);
        CreateStreetPerson(firstTourist, null, fabric, false);
        CreateStreetPerson(new Vector2Int(5, 3), "照護者", fabric, false);
        var occupied = new HashSet<Vector2Int> { firstTourist };
        for (int i = 0; i < 10;)
        {
            var cell = new Vector2Int(Random.Range(0, StreetSize), Random.Range(1, StreetSize));
            if (InPlaza(cell) || cell.y == 0 || cell == DepartureCell || !occupied.Add(cell))
                continue;
            CreateStreetPerson(cell, i % 4 == 0 ? "在地住戶" : null,
                (i % 3) switch { 0 => fabric, 1 => jade, _ => signOxblood }, false);
            i++;
        }
    }

    private void CreateStreetPerson(Vector2Int cell, string name, Material clothing, bool elder)
    {
        string avatarName = streetRoster[streetPeople.Count];
        string path = "StreetPeople/" + avatarName;
        GameObject model = Resources.Load<GameObject>(path);
        if (model == null)
        {
            Debug.LogError($"Street avatar is missing: {path}", this);
            return;
        }
        Transform person = Group(name ?? "遊客", world, CellCenter(cell));
        float height = elder ? .94f : 1f + (streetPeople.Count % 4 - 1) * .025f;
        person.localScale = Vector3.one * height;
        person.localRotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
        GameObject avatar = Instantiate(model, person, false);
        avatar.transform.localPosition = Vector3.zero;
        // Blender's FBX export converts the source to Unity's Y-up axes.
        avatar.transform.localRotation = Quaternion.identity;
        foreach (Renderer renderer in avatar.GetComponentsInChildren<Renderer>())
        {
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                string materialName = materials[i].name;
                if (!avatarMaterials.TryGetValue(materialName, out Material material))
                {
                    Texture2D texture = Resources.Load<Texture2D>("StreetPeople/" + materialName);
                    if (texture == null) continue;
                    material = Paint(materialName, Color.white, texture, Vector2.one);
                    if (materialName.EndsWith("_opacity", System.StringComparison.Ordinal))
                    {
                        material.SetFloat("_AlphaClip", 1);
                        material.SetFloat("_Cutoff", .36f);
                        material.SetFloat("_Cull", 0);
                        material.EnableKeyword("_ALPHATEST_ON");
                        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                    }
                    avatarMaterials.Add(materialName, material);
                }
                materials[i] = material;
            }
            renderer.sharedMaterials = materials;
            if (renderer.name == "Top_tee")
            {
                var tint = new MaterialPropertyBlock();
                tint.SetColor("_BaseColor", clothing.color);
                renderer.SetPropertyBlock(tint);
            }
            else if (renderer.name == "Outfit_original")
            {
                var tint = new MaterialPropertyBlock();
                tint.SetColor("_BaseColor", ClothingTints[System.Array.IndexOf(AvatarNames, avatarName)]);
                renderer.SetPropertyBlock(tint);
            }
        }

        var resident = new StreetPerson
        {
            Root = person, Cell = cell, PreviousCell = cell, NextCell = cell,
            Destination = CellCenter(cell), Name = name,
            Pause = Random.Range(0f, 1.2f), Pace = elder ? Random.Range(.71f, .84f) : Random.Range(.92f, 1.15f)
        };
        SetUpStreetAnimation(resident, avatar, path);
        streetPeople.Add(resident);
    }

    private void SetUpStreetAnimation(StreetPerson person, GameObject avatar, string path)
    {
        AnimationClip idle = null;
        AnimationClip walk = null;
        foreach (AnimationClip clip in Resources.LoadAll<AnimationClip>(path))
        {
            if (clip.name.EndsWith("Idle", System.StringComparison.OrdinalIgnoreCase)) idle = clip;
            if (clip.name.EndsWith("Walk", System.StringComparison.OrdinalIgnoreCase)) walk = clip;
        }
        if (idle == null || walk == null)
        {
            Debug.LogError($"Street avatar has no idle or walk clip: {path}", this);
            return;
        }

        Animator animator = avatar.GetComponent<Animator>();
        if (animator == null) animator = avatar.AddComponent<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        foreach (var skin in avatar.GetComponentsInChildren<SkinnedMeshRenderer>())
            skin.updateWhenOffscreen = true;
        foreach (var bone in avatar.GetComponentsInChildren<Transform>())
            if (bone.name.EndsWith("Hips", System.StringComparison.OrdinalIgnoreCase))
            {
                person.Hips = bone;
                person.RestHips = person.Root.InverseTransformPoint(bone.position);
                break;
            }
        person.Graph = PlayableGraph.Create(avatar.name);
        person.Graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        person.Mixer = AnimationMixerPlayable.Create(person.Graph, 2);
        person.Idle = AnimationClipPlayable.Create(person.Graph, idle);
        person.Walk = AnimationClipPlayable.Create(person.Graph, walk);
        person.Graph.Connect(person.Idle, 0, person.Mixer, 0);
        person.Graph.Connect(person.Walk, 0, person.Mixer, 1);
        person.Mixer.SetInputWeight(0, 1);
        person.Mixer.SetInputWeight(1, 0);
        person.IdleTime = Random.Range(0, idle.length);
        person.WalkTime = Random.Range(0, walk.length);
        var output = AnimationPlayableOutput.Create(person.Graph, "Street avatar", animator);
        output.SetSourcePlayable(person.Mixer);
        person.Graph.Play();
        person.Idle.SetTime(person.IdleTime);
        AnimateStreetPerson(person, 0);
    }

    private static void AnimateStreetPerson(StreetPerson person, float dt)
    {
        if (!person.Graph.IsValid()) return;
        person.IdleTime = (person.IdleTime + dt) % person.Idle.GetAnimationClip().length;
        person.WalkTime = (person.WalkTime + dt * person.Pace / 1.2f) % person.Walk.GetAnimationClip().length;
        person.Idle.SetTime(person.IdleTime);
        person.Walk.SetTime(person.WalkTime);
        person.Mixer.SetInputWeight(0, 1 - person.Stride);
        person.Mixer.SetInputWeight(1, person.Stride);
        person.Graph.Evaluate();
        if (person.Hips != null)
        {
            // The maze drives translation. Keep motion-capture travel from shifting
            // the visible body outside its reserved position or jumping at a loop.
            Vector3 hips = person.Root.InverseTransformPoint(person.Hips.position);
            hips.x = person.RestHips.x;
            hips.z = person.RestHips.z;
            person.Hips.position = person.Root.TransformPoint(hips);
        }
    }

    private void RestartSquare()
    {
        enteredStreet = finished = timedOut = false;
        foodCount = scrapes = 0;
        timeLeft = TimeLimit;
        speed = impact = hintTime = contactGrace = strideDistance = gaitWeight = 0;
        rider.enabled = false;
        rider.transform.SetPositionAndRotation(world.TransformPoint(0, .04f, -20.38f), world.rotation);
        rider.enabled = true;
        UpdateWalkingView(0, 0);
        scentTrail.Clear();
        scentPulse = 0;
        scentFood = -1;
        exitDoor.SetActive(true);
        for (int i = 0; i < squareStalls.Length; i++)
        {
            int oldLot = previousLots[i];
            int lot = oldLot < 0 ? Random.Range(0, FoodLots.GetLength(1)) :
                (oldLot + Random.Range(1, FoodLots.GetLength(1))) % FoodLots.GetLength(1);
            previousLots[i] = lot;
            foodCells[i] = FoodLots[i, lot];
            foundFoods[i] = false;
            PlaceStall(i);
            var plume = stallScents[i];
            plume.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            plume.Simulate(4f, false, true);
            plume.Play(false);
        }
        foreach (var door in alleyDoors)
        {
            door.OpenAngle = 0;
            door.Hinge.localRotation = Quaternion.identity;
            if (door.SecondHinge != null) door.SecondHinge.localRotation = Quaternion.identity;
        }
        foreach (var person in streetPeople)
        {
            person.Root.localPosition = CellCenter(person.Cell);
            person.PreviousCell = person.NextCell = person.Cell;
            person.Destination = person.Root.localPosition;
            person.Pause = Random.Range(0f, 1.2f);
            person.Stride = 0;
            person.YieldTime = 0;
        }
        Show("從街門進入。找到三個攤位，再從另一頭的出口走出去。", 5);
    }

    private void PlaceStall(int food)
    {
        Vector2Int cell = foodCells[food];
        int side = 0;
        while (side < 3 && streets[cell.x, cell.y, side]) side++;
        Vector2Int axis = PlazaDirections[side];
        Vector3 normal = new(axis.x, 0, axis.y);
        Transform stall = squareStalls[food];
        stall.localPosition = CellCenter(cell) + normal * 1.50f;
        stall.localRotation = Quaternion.LookRotation(Vector3.Cross(normal, Vector3.up), Vector3.up);
    }

    private void UpdateSquareStreet()
    {
        if (!squareReady) return;
        var keys = Keyboard.current;
        var pad = Gamepad.current;
        if (keys?.rKey.wasPressedThisFrame == true || pad?.startButton.wasPressedThisFrame == true)
            RestartSquare();
        float dt = Time.deltaTime;
        if (finished || timedOut || enteredStreet && !ConsumeTime(dt))
        {
            WalkStreetPeople(dt);
            return;
        }
        MoveWithInput(keys, pad, dt, enteredStreet);
        WalkStreetPeople(dt);
        if (timedOut) return;
        impact = Mathf.MoveTowards(impact, 0, dt * 2.9f);
        messageTime -= dt;
        hintTime -= dt;
        foreach (var door in alleyDoors)
        {
            door.Hinge.localRotation = Quaternion.RotateTowards(door.Hinge.localRotation,
                Quaternion.Euler(0, door.OpenAngle, 0), dt * 145f);
            if (door.SecondHinge != null)
                door.SecondHinge.localRotation = Quaternion.RotateTowards(door.SecondHinge.localRotation,
                    Quaternion.Euler(0, -door.OpenAngle, 0), dt * 145f);
        }

        Vector3 local = world.InverseTransformPoint(rider.transform.position);
        if (!enteredStreet && local.z > -StreetEdge + .18f)
        {
            enteredStreet = true;
            Show("沿著香氣找食物。靠近居民可按互動鍵問路。", 4);
        }
        if (foodCount == Foods.Length && local.z > StreetEdge + 1.1f && Mathf.Abs(local.x) < GateWidth / 2)
        {
            finished = true;
            speed = 0;
            return;
        }

        if (keys?.eKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true)
            InteractSquare();
        UpdateScentTrail(dt);
    }

    private void WalkStreetPeople(float dt)
    {
        Vector3 player = world.InverseTransformPoint(rider.transform.position);
        player.y = 0;
        foreach (var person in streetPeople)
        {
            Vector3 position = person.Root.localPosition;
            if (position == person.Destination)
            {
                person.Pause -= dt;
                if (person.Pause <= 0)
                    ChooseStreetPath(person, player);
            }
            Vector3 next = Vector3.MoveTowards(position, person.Destination, dt * person.Pace);
            bool approachingPlayer = (next - player).sqrMagnitude < PedestrianYieldDistance * PedestrianYieldDistance &&
                (next - player).sqrMagnitude < (position - player).sqrMagnitude && person.NextCell != person.Cell;
            if (approachingPlayer)
            {
                next = position;
                person.YieldTime += dt;
                if (person.YieldTime > .23f && person.NextCell != person.Cell)
                {
                    person.PreviousCell = person.NextCell;
                    person.NextCell = person.Cell;
                    person.Destination = FindYieldSpot(person, player);
                }
            }
            else
            {
                person.YieldTime = 0;
            }
            Vector3 step = next - position;
            if (step.sqrMagnitude > .0000001f)
            {
                person.Root.localRotation = Quaternion.RotateTowards(person.Root.localRotation,
                    Quaternion.LookRotation(step), dt * 300f);
                person.Root.localPosition = next;
                if (next == person.Destination)
                {
                    if (person.Cell != person.NextCell)
                        person.PreviousCell = person.Cell;
                    person.Cell = person.NextCell;
                    person.Pause = Random.value < .19f ? Random.Range(.65f, 2.1f) : 0;
                }
            }
            person.Stride = Mathf.MoveTowards(person.Stride, step.sqrMagnitude > 0 ? 1 : 0, dt * 5f);
            AnimateStreetPerson(person, dt);
        }
    }

    private Vector3 FindYieldSpot(StreetPerson person, Vector3 player)
    {
        Vector3 center = CellCenter(person.Cell);
        Vector3 approach = player - center;
        if (approach.sqrMagnitude < .001f)
            approach = world.InverseTransformDirection(rider.transform.forward);
        Vector3 side = Vector3.Cross(Vector3.up, approach.normalized);
        Vector3 position = person.Root.localPosition;
        foreach (float direction in new[] { 1f, -1f })
        {
            Vector3 pocket = center + side * (direction * 1.08f);
            if ((pocket - player).sqrMagnitude < 1f) continue;
            if (!StreetPathBlocked(person.Root.position, pocket - position))
                return pocket;
        }
        return center;
    }

    private void ChooseStreetPath(StreetPerson person, Vector3 player)
    {
        Vector2Int cell = person.Cell;
        Vector2Int chosen = cell;
        float best = float.NegativeInfinity;
        for (int direction = 0; direction < 4; direction++)
        {
            if (!streets[cell.x, cell.y, direction]) continue;
            var door = streetDoors[cell.x, cell.y, direction];
            Vector2Int next = cell + PlazaDirections[direction];
            if (StreetCellOccupied(person, next)) continue;
            if (door != null && Quaternion.Angle(door.Hinge.localRotation, Quaternion.identity) < 84f)
            {
                if ((person.Root.localPosition - door.Frame.localPosition).sqrMagnitude > 2.5f * 2.5f) continue;
                if ((rider.transform.position - door.Frame.position).sqrMagnitude > 1.55f * 1.55f)
                    OpenSquareDoor(door, person.Root.position);
                continue;
            }
            Vector3 target = CellCenter(next);
            // Test the full segment against stall counters, benches and other solid scenery.
            Vector3 step = target - person.Root.localPosition;
            float fraction = Mathf.Clamp01(Vector3.Dot(player - person.Root.localPosition, step) / step.sqrMagnitude);
            Vector3 nearest = person.Root.localPosition + step * fraction;
            if ((nearest - player).sqrMagnitude < PedestrianYieldDistance * PedestrianYieldDistance &&
                (nearest - player).sqrMagnitude < (person.Root.localPosition - player).sqrMagnitude)
                continue;
            if (StreetPathBlocked(person.Root.position, step)) continue;
            float score = Random.value - (next == person.PreviousCell ? 8 : 0);
            if (score <= best) continue;
            chosen = next;
            best = score;
        }

        if (chosen == cell)
        {
            if ((person.Root.localPosition - CellCenter(cell)).sqrMagnitude < .05f &&
                (player - person.Root.localPosition).sqrMagnitude < 2.3f * 2.3f)
                person.Destination = FindYieldSpot(person, player);
            person.Pause = Random.Range(.5f, 1.15f);
            return;
        }

        person.NextCell = chosen;
        person.Destination = CellCenter(chosen);
    }

    private bool StreetCellOccupied(StreetPerson person, Vector2Int destination)
    {
        foreach (var other in streetPeople)
            if (other != person && (other.Cell == destination || other.NextCell == destination))
                return true;
        return false;
    }

    private bool StreetPathBlocked(Vector3 origin, Vector3 step)
    {
        int count = Physics.SphereCastNonAlloc(origin + Vector3.up * .6f, .17f,
            world.TransformDirection(step.normalized), streetPathHits, step.magnitude,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (streetPathHits[i].collider != rider)
                return true;
        return false;
    }

    private Vector3 AllowPlayerStepPastCrowd(Vector3 step)
    {
        Vector3 horizontal = new(step.x, 0, step.z);
        float allowed = horizontal.magnitude;
        if (allowed < .00001f) return step;
        Vector3 direction = horizontal / allowed;
        foreach (var person in streetPeople)
        {
            Vector3 offset = person.Root.position - rider.transform.position;
            offset.y = 0;
            float ahead = Vector3.Dot(offset, direction);
            if (ahead <= 0 || ahead > allowed + CrowdClearance) continue;
            float sideSquared = offset.sqrMagnitude - ahead * ahead;
            float clearanceSquared = CrowdClearance * CrowdClearance;
            if (sideSquared >= clearanceSquared) continue;
            allowed = Mathf.Min(allowed, Mathf.Max(0, ahead - Mathf.Sqrt(clearanceSquared - sideSquared)));
        }
        return direction * allowed + Vector3.up * step.y;
    }

    private bool InReach(Transform item, Vector3 target, float reach)
    {
        Vector3 origin = rider.transform.position + Vector3.up;
        if ((target - origin).sqrMagnitude > reach * reach) return false;
        return !Physics.Linecast(origin, target, out RaycastHit hit, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(item);
    }

    private int ReachableFood()
    {
        if (!enteredStreet) return -1;
        for (int i = 0; i < Foods.Length; i++)
        {
            Transform stall = squareStalls[i];
            if (!foundFoods[i] && InReach(stall, stall.TransformPoint(-.37f, 1f, 0), 1.33f))
                return i;
        }
        return -1;
    }

    private StreetPerson ReachableResident()
    {
        StreetPerson closest = null;
        float best = 1.91f;
        foreach (var person in streetPeople)
        {
            if (person.Name == null) continue;
            float distance = Vector3.Distance(rider.transform.position, person.Root.position);
            if (distance >= best || !InReach(person.Root, person.Root.position + Vector3.up, best)) continue;
            closest = person;
            best = distance;
        }
        return closest;
    }

    private void InteractSquare()
    {
        AlleyDoor door = ReachableDoor();
        if (door != null)
        {
            OpenSquareDoor(door, rider.transform.position);
            return;
        }
        int food = ReachableFood();
        if (food >= 0)
        {
            CollectSquareFood(food);
            return;
        }
        StreetPerson resident = ReachableResident();
        if (resident != null) GiveSquareHint(resident);
    }

    private static void OpenSquareDoor(AlleyDoor door, Vector3 from)
    {
        float side = door.Frame.InverseTransformPoint(from).z;
        door.OpenAngle = door.SecondHinge != null || side >= 0 ? 94 : -94;
    }

    private AlleyDoor ReachableDoor()
    {
        AlleyDoor nearest = null;
        float best = float.PositiveInfinity;
        Vector3 player = rider.transform.position;
        foreach (var door in alleyDoors)
        {
            if (door.OpenAngle != 0) continue;
            Vector3 local = door.Frame.InverseTransformPoint(player);
            if (door.SecondHinge != null && local.z < -.035f) continue;
            Vector3 offset = door.Frame.position - player;
            offset.y = 0;
            float score = offset.magnitude - .32f * Vector3.Dot(rider.transform.forward, offset.normalized);
            if (offset.sqrMagnitude > 1.9f * 1.9f || score >= best) continue;
            if (!InReach(door.Frame, door.Frame.TransformPoint(0, 1.08f, 0), 1.9f) &&
                !InReach(door.Frame, door.Frame.TransformPoint(-.29f, 1.08f, 0), 1.9f) &&
                !InReach(door.Frame, door.Frame.TransformPoint(.29f, 1.08f, 0), 1.9f))
                continue;
            nearest = door;
            best = score;
        }
        return nearest;
    }

    private void CollectSquareFood(int food)
    {
        if (foundFoods[food]) return;
        foundFoods[food] = true;
        foodCount++;
        hintTime = 0;
        stallScents[food].Stop(false, ParticleSystemStopBehavior.StopEmitting);
        sound.PlayOneShot(bell, .42f);
        exitDoor.SetActive(foodCount != Foods.Length);
        Show(foodCount == Foods.Length ? "三樣食物都收齊了！找「鹿港老街・出口」。" :
            $"收集到{Foods[food]}！", 4);
    }

    private void GiveSquareHint(StreetPerson resident)
    {
        Vector2Int cell = PlayerCell();
        Vector2Int next = NextStreetCell(cell, out int food);
        hintName = resident.Name;
        hintPoint = next != cell ? world.TransformPoint(CellCenter(next)) : food < 0
            ? world.TransformPoint(0, 0, StreetEdge + 1.2f) : squareStalls[food].position;
        float angle = HintAngle();
        int direction = angle < -30 ? 0 : angle > 30 ? 2 : 1;
        string destination = food < 0 ? "鹿港老街出口" : Foods[food] + "攤位";
        if (Mathf.Abs(angle) > 140)
        {
            hintSpeech = $"先轉身，往{destination}行。";
        }
        else
        {
            string[] steps = { "先對倒手爿行", "先直直行", "先對正手爿行" };
            hintSpeech = $"{steps[direction]}，去揣{destination}。";
            if (direction < grannyVoices.Length && grannyVoices[direction] != null)
                sound.PlayOneShot(grannyVoices[direction], resident.Name == "阿公" ? .68f : .84f);
        }
        hintTime = 7;
    }

    private float HintAngle()
    {
        Vector3 offset = hintPoint - rider.transform.position;
        offset.y = 0;
        return Vector3.SignedAngle(rider.transform.forward, offset, Vector3.up);
    }

    private Vector2Int NextStreetCell(Vector2Int start, out int food)
    {
        var queue = new Queue<Vector2Int>();
        var visited = new bool[StreetSize, StreetSize];
        var first = new Vector2Int[StreetSize, StreetSize];
        visited[start.x, start.y] = true;
        first[start.x, start.y] = start;
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            Vector2Int current = queue.Dequeue();
            if (foodCount == Foods.Length && current == DepartureCell)
            {
                food = -1;
                return first[current.x, current.y];
            }
            for (int i = 0; i < foodCells.Length; i++)
            {
                if (foundFoods[i] || current != foodCells[i]) continue;
                food = i;
                return first[current.x, current.y];
            }
            for (int d = 0; d < 4; d++)
            {
                if (!streets[current.x, current.y, d]) continue;
                Vector2Int next = current + PlazaDirections[d];
                if (visited[next.x, next.y]) continue;
                visited[next.x, next.y] = true;
                first[next.x, next.y] = current == start ? next : first[current.x, current.y];
                queue.Enqueue(next);
            }
        }
        food = -1;
        return start;
    }

    private float SquareScent()
    {
        float nearest = 15f;
        for (int i = 0; i < squareStalls.Length; i++)
            if (!foundFoods[i])
                nearest = Mathf.Min(nearest, Vector3.Distance(squareStalls[i].position, rider.transform.position));
        return 1 - nearest / 15f;
    }

    private void BuildScentTrail()
    {
        scentTrail = Group("路口香氣流向", world).gameObject.AddComponent<ParticleSystem>();
        scentTrail.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = scentTrail.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 100;
        var emission = scentTrail.emission;
        emission.enabled = false;
        var shape = scentTrail.shape;
        shape.enabled = false;
        var fade = scentTrail.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .19f), new GradientAlphaKey(0, 1) });
        fade.color = gradient;
        var renderer = scentTrail.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = smoke;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        scentTrail.Play();
    }

    private void UpdateScentTrail(float dt)
    {
        if (foodCount == Foods.Length)
        {
            scentFood = -1;
            return;
        }
        scentPulse -= dt;
        if (scentPulse > 0) return;
        scentPulse = .13f;
        Vector2Int cell = PlayerCell();
        Vector2Int next = NextStreetCell(cell, out scentFood);
        if (scentFood < 0) return;

        Vector3 from = enteredStreet ? world.TransformPoint(CellCenter(cell)) : world.TransformPoint(0, 0, -20.1f);
        scentTarget = !enteredStreet ? world.TransformPoint(CellCenter(EntryCell)) : next != cell
            ? world.TransformPoint(CellCenter(next)) : squareStalls[scentFood].TransformPoint(-.36f, 0, 0);
        Vector3 flow = scentTarget - from;
        flow.y = 0;
        if (flow.sqrMagnitude < .01f) return;
        float phase = Mathf.Repeat(Time.time * .85f, 1);
        for (int i = 0; i < 5; i++)
        {
            float along = Mathf.Repeat(phase + i * .2f, 1);
            var particle = new ParticleSystem.EmitParams
            {
                position = from + flow * along + Vector3.up * (.72f + Random.Range(-.10f, .12f)),
                velocity = flow.normalized * .62f + Vector3.up * .16f,
                startSize = Random.Range(.25f, .39f),
                startLifetime = .66f,
                startColor = AromaGold
            };
            scentTrail.Emit(particle, 1);
        }
    }

    private void DrawSquareStreet(float width, float height)
    {
        Color ink = new(.074f, .056f, .052f, .94f);
        Color paper = new(.99f, .92f, .81f);
        int seconds = Mathf.CeilToInt(timeLeft);
        Fill(new Rect(23, 22, 340, 130), ink);
        Fill(new Rect(23, 22, 340, 3), Accent);
        Text(new Rect(40, 29, 304, 34), "鹿港老街・聞香尋路", 25, paper, true);
        for (int i = 0; i < Foods.Length; i++)
        {
            string mark = foundFoods[i] ? "✓" : "○";
            Text(new Rect(42 + i * 103, 70, 101, 23), $"{mark} {Foods[i]}", 17, foundFoods[i] ? Accent : paper);
        }
        string scentLabel = foodCount == 3 ? "尋找出口" : "沿金色香氣走";
        if (scentFood >= 0)
        {
            Vector3 offset = scentTarget - rider.transform.position;
            offset.y = 0;
            float angle = Vector3.SignedAngle(rider.transform.forward, offset, Vector3.up);
            string arrow = Mathf.Abs(angle) > 135 ? "↓" : angle < -28 ? "←" : angle > 28 ? "→" : "↑";
            scentLabel = $"{arrow} {Foods[scentFood]}香氣";
        }
        Text(new Rect(41, 105, 124, 27), scentLabel, 16, Accent);
        if (foodCount < 3)
        {
            Fill(new Rect(145, 116, 198, 6), new Color(.34f, .25f, .2f));
            Fill(new Rect(145, 116, 198 * Mathf.Lerp(.20f, 1, SquareScent()), 6), Accent);
        }
        Fill(new Rect(width - 222, 22, 199, 76), ink);
        Text(new Rect(width - 208, 27, 173, 34), $"剩餘 {seconds / 60:00}:{seconds % 60:00}", 24,
            timeLeft <= 30 ? new Color(1, .46f, .35f) : paper, true);
        Text(new Rect(width - 208, 63, 173, 22), enteredStreet ? $"碰撞 {scrapes} 次" : "進街門後開始計時", 15, paper);

        bool gamepad = Gamepad.current != null;
        Fill(new Rect(23, height - 54, width - 46, 32), ink);
        Text(new Rect(37, height - 54, width - 74, 32), gamepad
            ? "RT 前進 · 左搖桿 轉身 · X 後退 · LT 停步 · A 互動 · Start 重來"
            : "W 前進 · A / D 轉身 · S 後退 · 空白鍵 停步 · E 互動 · R 重來", 16, paper);

        if (!finished && !timedOut)
        {
            int food = ReachableFood();
            StreetPerson local = ReachableResident();
            AlleyDoor door = ReachableDoor();
            string key = gamepad ? "A" : "E";
            string notice = door != null ? $"按 {key} 開啟{door.ShopName ?? "木門"}" :
                impact > 0 ? message : food >= 0 ? $"按 {key} 收集{Foods[food]}" :
                local != null ? $"按 {key} 向{local.Name}問路" : messageTime > 0 ? message : null;
            if (hintTime > 0 && impact <= 0 && food < 0 && door == null)
            {
                float angle = HintAngle();
                string arrow = Mathf.Abs(angle) > 145 ? "↓" : angle < -28 ? "←" : angle > 28 ? "→" : "↑";
                notice = $"{arrow}  {hintName}｜{hintSpeech}";
            }
            if (!string.IsNullOrEmpty(notice))
            {
                Fill(new Rect(width / 2 - 285, height - 105, 570, 36), ink);
                Text(new Rect(width / 2 - 277, height - 105, 554, 36), notice, 17, paper, centered: true);
            }
            if (impact > 0)
                Fill(new Rect(0, 0, width, height), new Color(.7f, .21f, .12f, impact * .3f));
            return;
        }

        Fill(new Rect(0, 0, width, height), new Color(.07f, .04f, .035f, .79f));
        var card = new Rect(width / 2 - 236, height / 2 - 106, 472, 212);
        Fill(card, ink);
        Fill(new Rect(card.x, card.y, card.width, 3), Accent);
        Text(new Rect(card.x, card.y + 22, card.width, 52),
            finished ? "成功走出鹿港老街" : "時間到", 33, paper, true, true);
        Text(new Rect(card.x, card.y + 81, card.width, 30),
            finished ? "帶著牛舌餅、蝦猴酥和麵茶離開" : $"已收集 {foodCount} / 3 樣食物", 21, paper, centered: true);
        Text(new Rect(card.x, card.y + 121, card.width, 26),
            $"剩餘 {seconds / 60:00}:{seconds % 60:00}  ·  碰撞扣時 {scrapes * CollisionPenalty:0} 秒", 16, paper, centered: true);
        Text(new Rect(card.x, card.y + 163, card.width, 28),
            "按 R 或 Start 再走一趟", 17, Accent, centered: true);
    }
}
