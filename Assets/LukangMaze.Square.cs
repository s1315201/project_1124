using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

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
    private Font streetFont;
    private Material streetLettering;
    private GameObject exitDoor;
    private bool enteredStreet;
    private int foodCount;
    private Vector3 hintPoint;
    private string hintSpeech, hintName;

    private sealed class StreetPerson
    {
        public Transform Root;
        public Transform[] Legs;
        public Vector3 Start, End;
        public float Progress, Pace;
        public int Direction;
        public string Name;
    }

    private void BuildSquareWorld()
    {
        world = Group("鹿港老街・方形迷宮", transform);
        InitializeStreetAppearance(48);
        streetFont = Font.CreateDynamicFontFromOSFont(
            new[] { "Microsoft JhengHei", "PingFang TC", "Noto Sans CJK TC", "Arial Unicode MS" }, 72);
        streetFont.RequestCharactersInTexture("鹿港老街・入口出瑤林半邊井埔頭金盛巷木雕童玩糕餅茶食牛舌蝦猴酥麵", 72);
        streetLettering = new Material(Resources.Load<Shader>("LukangWorldLetters"))
        {
            mainTexture = streetFont.material.mainTexture
        };
        BuildStreetGraph();
        DrawStreetWalls();
        BuildStreetGates();
        BuildPlaza();
        BuildStreetPeople();
        for (int i = 0; i < Foods.Length; i++)
        {
            squareStalls[i] = BuildFoodStall(world, i, Vector3.zero);
            StreetSign(squareStalls[i], Foods[i], new Vector3(-.13f, 1.75f, 0), -90, 1.13f);
            var stand = squareStalls[i];
            Box(stand, "布棚", new Vector3(0, 2.02f, 0), new Vector3(.98f, .08f, 1.67f), i == 1 ? jade : red);
            foreach (float side in new[] { -1f, 1f })
                Box(stand, "棚架", new Vector3(.25f, 1.48f, side * .64f), new Vector3(.055f, 1.03f, .055f), wood);
            stallScents[i] = Plume(stand, new Vector3(-.18f, 1.46f, 0), 90);
        }
        BuildWalker();
        RestartSquare();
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
            OpenStreet(cell, selected, random.Next(4) == 0);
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
        if (connected && !bottlenecks[cell.x, cell.y, direction]) return;
        Vector2Int axis = PlazaDirections[direction];
        Vector3 normal = new(axis.x, 0, axis.y);
        Vector3 midpoint = center + normal * StreetCell / 2;
        float yaw = axis.x == 0 ? 0 : 90;
        if (entrance || departure || connected)
        {
            float opening = entrance || departure ? GateWidth : 1.72f;
            float length = (StreetCell - opening) / 2;
            Vector3 tangent = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            float shift = (opening + length) / 2;
            Wall(world, midpoint - tangent * shift, length, yaw);
            Wall(world, midpoint + tangent * shift, length, yaw);
            return;
        }
        Wall(world, midpoint, StreetCell, yaw);
        float facing = Quaternion.LookRotation(-normal).eulerAngles.y;
        Vector3 face = midpoint - normal * .18f;
        bool plazaFront = InPlaza(cell) || InPlaza(cell + axis);
        int frontage = (cell.x * 7 + cell.y * 11 + direction * 3) % 5;
        if (!plazaFront && frontage > 1) return;
        Door(world, face, facing);
        Vector3 lantern = face + Quaternion.Euler(0, facing, 0) * new Vector3(.84f, 2.29f, .21f);
        Lantern(world, lantern);
        if ((cell.x + cell.y) % 3 == 0)
            Pot(world, lantern - Vector3.up * 2.29f - normal * .11f);
        if (plazaFront || (cell.x + cell.y + direction) % 4 == 0)
        {
            BuildTownhouseUpper(midpoint, facing);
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
            Wall(world, new Vector3(side * 1.72f, 0, -19.8f), 3.65f, 90);
            Wall(world, new Vector3(side * 1.72f, 0, 19.2f), 2.5f, 90);
        }
        Wall(world, new Vector3(0, 0, -21.63f), 3.6f);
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
        StreetSign(gate, title, new Vector3(0, 2.68f, -.27f), signYaw, 2.77f);
    }

    private void StreetSign(Transform parent, string title, Vector3 position, float yaw, float width, bool post = false)
    {
        Transform sign = Group(title, parent, position);
        sign.localRotation = Quaternion.Euler(0, yaw, 0);
        Box(sign, "木牌", Vector3.zero, new Vector3(width, .46f, .054f), trim);
        if (post)
            Box(sign, "指標木柱", new Vector3(width * .41f, -position.y / 2, -.07f),
                new Vector3(.09f, position.y, .10f), wood, true);
        Transform face = Group("題字", sign, new Vector3(0, 0, .033f));
        face.localRotation = Quaternion.Euler(0, 180, 0);
        var letters = face.gameObject.AddComponent<TextMesh>();
        letters.font = streetFont;
        letters.fontSize = 72;
        letters.characterSize = width / (title.Length * 7.6f);
        letters.anchor = TextAnchor.MiddleCenter;
        letters.alignment = TextAlignment.Center;
        letters.color = new Color(1f, .86f, .57f);
        letters.text = title;
        face.GetComponent<MeshRenderer>().sharedMaterial = streetLettering;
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
        Wall(well, new Vector3(0, 0, .02f), 2.32f);
        StreetSign(well, "半邊井", new Vector3(0, 1.63f, -.19f), 180, 1.12f);
        StreetSign(plaza, "瑤林街・半邊井", new Vector3(0, 2.32f, -4.55f), 180, 2.12f, true);
        StreetSign(plaza, "埔頭街", new Vector3(3.75f, 2.31f, 2.65f), -90, 1.27f, true);
        StreetSign(plaza, "金盛巷", new Vector3(-4.65f, 2.32f, -2.55f), 90, 1.28f, true);
        Pot(plaza, new Vector3(-2.12f, 0, -.25f));
        BuildHandcraftStand(plaza, new Vector3(4.77f, 0, -3.9f), "木雕・童玩");
        BuildHandcraftStand(plaza, new Vector3(-4.7f, 0, 3.8f), "糕餅・茶食");
    }

    private void BuildHandcraftStand(Transform root, Vector3 position, string title)
    {
        Transform booth = Group(title, root, position);
        Box(booth, "櫃檯", new Vector3(0, .48f, 0), new Vector3(1.52f, .96f, .62f), wood, true);
        Box(booth, "布棚", new Vector3(0, 1.98f, 0), new Vector3(1.74f, .1f, .89f), jade);
        for (int i = -1; i <= 1; i++)
            Shape(booth, "竹編小籃", PrimitiveType.Cylinder, new Vector3(.46f * i, 1.07f, 0),
                new Vector3(.26f, .11f, .26f), brass);
        StreetSign(booth, title, new Vector3(0, 1.68f, -.38f), 180, 1.48f);
        if (title == "糕餅・茶食")
        {
            var vapor = Plume(booth, new Vector3(0, 1.27f, -.2f), 0);
            var emission = vapor.emission;
            emission.rateOverTime = 11;
            vapor.Play(false);
        }
    }

    private void BuildStreetPeople()
    {
        CreateStreetPerson(new Vector2Int(3, 3), 0, "阿嬤", fabric, true, false);
        CreateStreetPerson(new Vector2Int(4, 5), 0, "阿公", jade, true, true);
        CreateStreetPerson(new Vector2Int(5, 4), 1, "阿嬤", red, true, false);
        CreateStreetPerson(new Vector2Int(3, 4), 1, "阿公", plaster, true, true);
        var random = new System.Random(240);
        for (int i = 0; i < 11; i++)
        {
            var cell = new Vector2Int(random.Next(StreetSize), random.Next(StreetSize));
            if (InPlaza(cell) || cell == EntryCell || cell == DepartureCell)
                cell = new Vector2Int(i < 5 ? 0 : 8, 1 + i % 7);
            int side = 0;
            while (!streets[cell.x, cell.y, side]) side++;
            CreateStreetPerson(cell, side, i % 4 == 0 ? "在地住戶" : null,
                i % 2 == 0 ? jade : brass, false, false);
        }
    }

    private void CreateStreetPerson(Vector2Int cell, int direction, string name, Material clothing, bool elder, bool hat)
    {
        Vector3 forward = CellCenter(cell + PlazaDirections[direction]) - CellCenter(cell);
        Vector3 lane = Vector3.Cross(Vector3.up, forward.normalized) * .48f;
        Vector3 start = CellCenter(cell) + lane + forward.normalized * .3f;
        Vector3 end = start + forward.normalized * (elder ? 2.45f : 2.92f);
        Transform person = Group(name ?? "遊客", world, start);
        person.rotation = Quaternion.LookRotation(forward);
        CapsuleCollider collider = person.gameObject.AddComponent<CapsuleCollider>();
        collider.center = Vector3.up * .76f;
        collider.height = 1.52f;
        collider.radius = .24f;
        var legs = Person(person, elder ? 1.08f : 1.18f, clothing, false);
        if (elder && !hat)
            Shape(person, "銀髮髻", PrimitiveType.Sphere, new Vector3(0, 1.34f, -.10f), new Vector3(.16f, .15f, .15f), grey);
        else if (hat || name == null)
            Shape(person, "斗笠", PrimitiveType.Sphere, new Vector3(0, elder ? 1.39f : 1.48f, 0),
                new Vector3(.42f, .135f, .40f), brass);
        streetPeople.Add(new StreetPerson
        {
            Root = person, Legs = legs, Start = start, End = end, Name = name,
            Direction = 1, Progress = .11f * (streetPeople.Count % 5), Pace = elder ? .53f : .84f
        });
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
        foreach (var person in streetPeople)
        {
            person.Root.localPosition = Vector3.Lerp(person.Start, person.End, person.Progress);
            person.Root.localRotation = Quaternion.LookRotation((person.End - person.Start) * person.Direction);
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
        var keys = Keyboard.current;
        var pad = Gamepad.current;
        if (keys?.rKey.wasPressedThisFrame == true || pad?.startButton.wasPressedThisFrame == true)
            RestartSquare();
        if (finished || timedOut) return;

        float dt = Time.deltaTime;
        if (enteredStreet && !ConsumeTime(dt)) return;
        MoveWithInput(keys, pad, dt, enteredStreet);
        if (timedOut) return;
        impact = Mathf.MoveTowards(impact, 0, dt * 2.9f);
        messageTime -= dt;
        hintTime -= dt;
        WalkStreetPeople(dt);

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
    }

    private void WalkStreetPeople(float dt)
    {
        foreach (var person in streetPeople)
        {
            float candidate = person.Progress + person.Direction * dt * person.Pace /
                Vector3.Distance(person.Start, person.End);
            Vector3 next = Vector3.Lerp(person.Start, person.End, candidate);
            Vector3 delta = world.TransformPoint(next) - rider.transform.position;
            delta.y = 0;
            bool walking = delta.sqrMagnitude > .62f * .62f;
            if (walking)
            {
                person.Progress = Mathf.Clamp01(candidate);
                if (person.Progress <= 0) person.Direction = 1;
                if (person.Progress >= 1) person.Direction = -1;
                person.Root.localPosition = next;
                person.Root.localRotation = Quaternion.LookRotation((person.End - person.Start) * person.Direction);
            }
            float swing = walking ? Mathf.Sin(person.Progress * 31) * 19 : 0;
            person.Legs[0].localRotation = Quaternion.Euler(swing, 0, 0);
            person.Legs[1].localRotation = Quaternion.Euler(-swing, 0, 0);
        }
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
        int food = ReachableFood();
        if (food >= 0)
        {
            CollectSquareFood(food);
            return;
        }
        StreetPerson resident = ReachableResident();
        if (resident != null) GiveSquareHint(resident);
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
        Text(new Rect(41, 105, 124, 27), foodCount == 3 ? "尋找出口" : "隔牆香氣", 15, paper);
        if (foodCount < 3)
        {
            Fill(new Rect(145, 116, 198, 6), new Color(.34f, .25f, .2f));
            Fill(new Rect(145, 116, 198 * SquareScent(), 6), Accent);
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
            string key = gamepad ? "A" : "E";
            string notice = impact > 0 ? message : food >= 0 ? $"按 {key} 收集{Foods[food]}" :
                local != null ? $"按 {key} 向{local.Name}問路" : messageTime > 0 ? message : null;
            if (hintTime > 0 && impact <= 0 && food < 0)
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
