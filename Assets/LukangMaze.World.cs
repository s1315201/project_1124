using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class LukangMaze
{
    private Transform world;
    private GameObject trafficModel;
    private Material wood, trim, dark, jade, red, brass, skin, grey, plaster, moss, fabric, wheel;
    private Material smoke;
    private Texture2D bricks, stones;

    private void BuildWorld()
    {
        world = Group("九曲巷  ·  3D", transform);
        world.localScale = new Vector3(AlleyScale, 1, AlleyScale);
        InitializeStreetAppearance(39);

        BuildJunctions();
        BuildWalker();
    }

    private void InitializeStreetAppearance(float groundSize)
    {
        wood = Paint("Old cypress", new Color(.25f, .129f, .067f));
        trim = Paint("Dark lacquer", new Color(.115f, .068f, .047f));
        dark = Paint("Roof tile", new Color(.16f, .19f, .18f));
        jade = Paint("Faded teal", new Color(.12f, .30f, .26f));
        red = Paint("Vermilion", new Color(.74f, .16f, .08f));
        brass = Paint("Warm yellow", new Color(.94f, .64f, .26f));
        skin = Paint("Skin", new Color(.75f, .49f, .33f));
        grey = Paint("Hair", new Color(.52f, .52f, .48f));
        plaster = Paint("Weathered plaster", new Color(.63f, .56f, .44f));
        moss = Paint("Foliage", new Color(.23f, .39f, .18f));
        fabric = Paint("Indigo", new Color(.18f, .25f, .39f));
        wheel = Paint("Rubber", new Color(.065f, .068f, .065f));
        bricks = Masonry(false);
        stones = Masonry(true);
        smoke = new Material(Resources.Load<Shader>("LukangAroma"));
        smoke.mainTexture = SoftParticle();

        var ground = Paint("Flagstone", Color.white, stones, new Vector2(36, 36));
        Box(world, "石板路", new Vector3(0, -.13f, 0), new Vector3(groundSize, .24f, groundSize), ground, true);
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(.69f, .57f, .45f);
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = .023f;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.51f, .46f, .40f);
    }

    private void BuildJunctions()
    {
        for (int i = 0; i < BranchCount; i++)
        {
            Transform arm = Group(new[] { "西巷", "北巷", "東巷" }[i], world);
            arm.localRotation = Quaternion.Euler(0, (i - 1) * 90, 0);
            branches[i] = arm;
            Wall(arm, new Vector3(-1.48f, 0, 6.52f), 10.42f, 90);
            Wall(arm, new Vector3(1.48f, 0, 5.13f), 7.64f, 90);
            Wall(arm, new Vector3(3.65f, 0, 11.68f), 10.52f);
            Wall(arm, new Vector3(5.09f, 0, 8.95f), 7.48f);
            branchCaps[i] = Wall(arm, new Vector3(8.8f, 0, 10.3f), 2.9f, 90);
            Door(arm, new Vector3(-1.32f, 0, 3.9f), 90);
            Door(arm, new Vector3(1.32f, 0, 7.15f), -90);
            Door(arm, new Vector3(5.3f, 0, 11.52f), 180);
            Lantern(arm, new Vector3(-1.02f, 2.42f, 3.06f));
            Pot(arm, new Vector3(-1.02f, 0, 5.12f));
            Pot(arm, new Vector3(1.04f, 0, 8.12f));
            Pot(arm, new Vector3(4.08f, 0, 11.26f));
            Lantern(arm, new Vector3(1.02f, 2.42f, 7.78f));
            Lantern(arm, new Vector3(7.96f, 2.47f, 10.3f));
            plumes[i, 0] = Plume(arm, new Vector3(0, 1.83f, 4.10f), 0);
            plumes[i, 1] = Plume(arm, new Vector3(0, 1.72f, 10.06f), 0);
            plumes[i, 2] = Plume(arm, new Vector3(3.57f, 1.64f, StallPosition.z), 90);
            plumes[i, 3] = Plume(arm, new Vector3(7.95f, 1.48f, StallPosition.z), 90);
        }
        for (int i = 0; i < Foods.Length; i++)
            foodStalls[i] = BuildFoodStall(world, i);
        exitWalk = BuildExit();
        wallScent = Plume(world, new Vector3(.25f, 1.42f, 5.4f), 90);
        var scentEmission = wallScent.emission;
        scentEmission.rateOverTime = 13;
        var wallScentVelocity = wallScent.velocityOverLifetime;
        wallScentVelocity.z = new ParticleSystem.MinMaxCurve(-1.6f, -1.34f);

        Transform entrance = Group("入口", world);
        Wall(entrance, new Vector3(-1.48f, 0, -6.62f), 10.62f, 90);
        Wall(entrance, new Vector3(1.48f, 0, -6.62f), 10.62f, 90);
        Wall(entrance, new Vector3(0, 0, -11.94f), 3.2f);
        Door(entrance, new Vector3(-1.32f, 0, -2.2f), 90);
        Door(entrance, new Vector3(1.32f, 0, -7.8f), -90);
        Lantern(entrance, new Vector3(-1.03f, 2.49f, -3.14f));
        Lantern(entrance, new Vector3(1.03f, 2.49f, -7.05f));
        Pot(entrance, new Vector3(1.08f, 0, -3.0f));
        BuildGranny();
        BuildVisitors();

        oncoming = Group("迎面攤車／遊客", transform);
        trafficBody = oncoming.gameObject.AddComponent<Rigidbody>();
        trafficBody.isKinematic = true;
        trafficBody.useGravity = false;
        var trafficCollider = oncoming.gameObject.AddComponent<BoxCollider>();
        trafficCollider.center = new Vector3(0, .63f, 0);
        trafficCollider.size = new Vector3(.90f, 1.24f, .9f);

    }

    private void BuildWalker()
    {
        Transform walker = Group("步行玩家", transform);
        rider = walker.gameObject.AddComponent<CharacterController>();
        rider.height = 1.65f;
        rider.radius = .29f;
        rider.center = new Vector3(0, .84f, 0);
        rider.skinWidth = .035f;
        rider.stepOffset = 0;
        rider.minMoveDistance = 0;
        Camera view = Camera.main;
        if (view == null)
        {
            view = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            view.tag = "MainCamera";
        }
        eyes = view.transform;
        eyes.SetParent(walker, false);
        view.fieldOfView = 67;
        view.nearClipPlane = .04f;
        view.farClipPlane = 85;
        sound = walker.gameObject.AddComponent<AudioSource>();
        sound.playOnAwake = false;
    }

    private void BuildGranny()
    {
        Transform granny = Group("搖扇的阿嬤", world, GrannyPosition);
        granny.localScale = new Vector3(1 / AlleyScale, 1, 1 / AlleyScale);
        granny.localRotation = Quaternion.Euler(0, 67, 0);
        Box(granny, "矮板凳", new Vector3(0, .24f, 0), new Vector3(.43f, .46f, .38f), wood);
        Person(granny, .82f, fabric, true);
        Transform fan = Group("蒲扇", granny, new Vector3(.27f, .7f, .33f));
        Shape(fan, "扇面", PrimitiveType.Sphere, Vector3.up * .13f,
            new Vector3(.24f, .31f, .035f), brass);
        Box(fan, "扇柄", Vector3.zero, new Vector3(.028f, .24f, .029f), wood);
        grannyFan = fan;
    }

    private Transform grannyFan;

    private void LateUpdate()
    {
        if (grannyFan != null)
            grannyFan.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 4.9f) * 24, 8, -23);
    }

    private void BuildTrafficAppearance()
    {
        if (trafficModel != null)
        {
            trafficModel.SetActive(false);
            Destroy(trafficModel);
        }
        oncoming.gameObject.SetActive(true);
        Transform model = Group(round == 1 ? "油紙傘" : "傳統木攤車", oncoming);
        trafficModel = model.gameObject;
        if (round == 1)
        {
            Person(model, 1.15f, jade, false);
            Box(model, "傘柄", new Vector3(.15f, 1.5f, .24f), new Vector3(.028f, .95f, .028f), wood);
            Shape(model, "傘面", PrimitiveType.Sphere, new Vector3(.1f, 1.91f, .13f),
                new Vector3(1.09f, .34f, .98f), brass);
            return;
        }

        Person(Group("小販", model, new Vector3(0, 0, -.54f)), 1.05f, plaster, false);
        Box(model, "車身", new Vector3(0, .52f, .13f), new Vector3(.81f, .33f, .88f), wood);
        Box(model, "檯面", new Vector3(0, .73f, .13f), new Vector3(.92f, .085f, 1.03f), trim);
        for (int i = -1; i <= 1; i += 2)
        {
            var tire = Shape(model, "木車輪", PrimitiveType.Cylinder, new Vector3(.44f * i, .28f, .13f),
                new Vector3(.55f, .054f, .55f), wheel);
            tire.transform.localRotation = Quaternion.Euler(0, 0, 90);
        }
        for (int i = -1; i <= 1; i++)
            Shape(model, "竹籃", PrimitiveType.Cylinder, new Vector3(i * .25f, .79f, .25f),
                new Vector3(.22f, .06f, .22f), brass);
    }

    private Transform[] Person(Transform root, float shoulders, Material clothes, bool seated)
    {
        var legs = new Transform[2];
        Shape(root, "身體", PrimitiveType.Capsule, new Vector3(0, shoulders - .16f, 0),
            new Vector3(.36f, .24f, .26f), clothes);
        Shape(root, "臉", PrimitiveType.Sphere, new Vector3(0, shoulders + .145f, .042f),
            new Vector3(.235f, .28f, .23f), skin);
        Shape(root, "頭髮", PrimitiveType.Sphere, new Vector3(0, shoulders + .24f, .012f),
            new Vector3(.246f, .16f, .245f), seated ? grey : trim);
        if (seated)
            Shape(root, "髮髻", PrimitiveType.Sphere, new Vector3(0, shoulders + .258f, -.10f),
                new Vector3(.127f, .132f, .13f), grey);
        for (int i = 0; i < legs.Length; i++)
        {
            float side = i == 0 ? -1 : 1;
            Box(root, "眼睛", new Vector3(side * .05f, shoulders + .16f, .151f),
                new Vector3(.02f, .014f, .013f), trim);
            Shape(root, "袖子", PrimitiveType.Capsule, new Vector3(side * .19f, shoulders - .16f, .065f),
                new Vector3(.12f, .17f, .13f), clothes);
            Shape(root, "手", PrimitiveType.Sphere, new Vector3(side * .21f, shoulders - .26f, .15f),
                new Vector3(.09f, .11f, .1f), skin);
            Transform leg = Group("腿", root, new Vector3(side * .096f, seated ? .46f : .68f, 0));
            legs[i] = leg;
            Box(leg, "褲管", new Vector3(0, seated ? -.195f : -.31f, seated ? .16f : 0),
                new Vector3(.15f, seated ? .34f : .62f, .145f), trim);
            Box(leg, "鞋", new Vector3(0, seated ? -.385f : -.605f, seated ? .23f : .05f),
                new Vector3(.143f, .12f, .26f), wheel);
        }
        return legs;
    }

    private Transform Wall(Transform root, Vector3 point, float length, float yaw = 0, float depth = .28f)
    {
        Transform frame = Group("紅磚牆", root, point);
        frame.localRotation = Quaternion.Euler(0, yaw, 0);
        Material finish = Paint("Red brick", Color.white, bricks, new Vector2(length / 1.92f, 2.8f / 1.4f));
        Box(frame, "磚牆", new Vector3(0, 1.4f, 0), new Vector3(length, 2.8f, depth), finish);
        var barrier = frame.gameObject.AddComponent<BoxCollider>();
        barrier.center = new Vector3(0, 1.49f, 0);
        barrier.size = new Vector3(length + .08f, 3.02f, depth + .04f);
        // Crosswise walls overlap at corners. Stagger their exposed horizontal faces.
        float crosswise = squareStreet && Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)) > .5f ? .024f : 0;
        Box(frame, "石牆腳", new Vector3(0, (.24f + crosswise) / 2, 0),
            new Vector3(length, .24f + crosswise, depth + .03f), plaster);
        Box(frame, "瓦頂", new Vector3(0, 2.83f + crosswise, 0),
            new Vector3(length + (squareStreet ? 0 : .09f), .12f, depth + .15f), dark);
        Box(frame, "頂脊", new Vector3(0, 2.93f + crosswise, 0),
            new Vector3(length + (squareStreet ? 0 : .07f), .11f, .20f), dark);
        return frame;
    }

    private Transform BuildExit()
    {
        Transform exit = Group("九曲巷出口", world);
        Wall(exit, new Vector3(10.94f, 0, 8.95f), 4.3f);
        Wall(exit, new Vector3(10.94f, 0, 11.68f), 4.3f);
        for (int side = -1; side <= 1; side += 2)
        {
            float z = StallPosition.z + side * 1.26f;
            Box(exit, "出口門柱", new Vector3(13.07f, 1.37f, z),
                new Vector3(.38f, 2.73f, .36f), trim, true);
            Lantern(exit, new Vector3(13.03f, 2.35f, StallPosition.z + side * .89f));
            Pot(exit, new Vector3(14.15f, 0, StallPosition.z + side * 1.53f));
        }
        Box(exit, "門楣", new Vector3(13.07f, 2.81f, StallPosition.z),
            new Vector3(.51f, .24f, 2.92f), wood);
        Box(exit, "門脊", new Vector3(13.07f, 2.99f, StallPosition.z),
            new Vector3(.73f, .16f, 3.14f), jade);
        Box(exit, "街口石板", new Vector3(14.45f, .008f, StallPosition.z),
            new Vector3(2.5f, .025f, 4.06f), plaster);
        return exit;
    }

    private void Door(Transform root, Vector3 point, float yaw)
    {
        Transform frame = Group("木門", root, point);
        frame.localRotation = Quaternion.Euler(0, yaw, 0);
        Box(frame, "外框", new Vector3(0, 1.04f, 0), new Vector3(1.21f, 2.08f, .13f), trim);
        for (int i = 0; i < 8; i++)
            Box(frame, "直木條", new Vector3((i - 3.5f) * .13f, .96f, .075f),
                new Vector3(.122f, 1.77f, .045f), wood);
        Box(frame, "門樑", new Vector3(0, 1.98f, .08f), new Vector3(1.23f, .12f, .09f), jade);
        Box(frame, "橫木", new Vector3(0, .42f, .11f), new Vector3(1.04f, .075f, .035f), trim);
        Box(frame, "對聯", new Vector3(-.59f, 1.25f, .105f), new Vector3(.08f, .89f, .022f), red);
        Box(frame, "對聯", new Vector3(.59f, 1.25f, .105f), new Vector3(.08f, .89f, .022f), red);
        Shape(frame, "銅把手", PrimitiveType.Sphere, new Vector3(.085f, 1.02f, .12f),
            new Vector3(.065f, .065f, .05f), brass);
    }

    private void Lantern(Transform root, Vector3 point)
    {
        Transform frame = Group("紅燈籠", root, point);
        Shape(frame, "燈籠", PrimitiveType.Sphere, Vector3.zero, new Vector3(.30f, .33f, .30f), red);
        Box(frame, "掛鉤", new Vector3(0, .25f, 0), new Vector3(.025f, .23f, .025f), trim);
        Box(frame, "流蘇", new Vector3(0, -.23f, 0), new Vector3(.055f, .14f, .053f), brass);
        Light light = frame.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1, .55f, .26f);
        light.range = 2.7f;
        light.intensity = 1.45f;
    }

    private void Pot(Transform root, Vector3 point)
    {
        Transform frame = Group("牆邊花盆", root, point);
        Shape(frame, "陶盆", PrimitiveType.Cylinder, new Vector3(0, .19f, 0),
            new Vector3(.38f, .19f, .38f), red, true);
        for (int i = 0; i < 6; i++)
        {
            float angle = i * 2.4f;
            Shape(frame, "葉", PrimitiveType.Sphere, new Vector3(Mathf.Cos(angle) * .15f, .51f + i * .03f, Mathf.Sin(angle) * .15f),
                new Vector3(.20f, .26f, .19f), moss);
        }
    }

    private Transform BuildFoodStall(Transform root, int food, Vector3? position = null)
    {
        Transform stall = Group(Foods[food] + "攤位", root, position ?? StallPosition);
        Box(stall, "木攤", new Vector3(0, .47f, 0), new Vector3(.63f, .94f, 1.34f), wood, true);
        Box(stall, "檯面", new Vector3(0, .96f, 0), new Vector3(.72f, .10f, 1.42f), trim);
        Box(stall, "攤布", new Vector3(-.325f, .59f, 0), new Vector3(.028f, .53f, 1.38f), jade);
        Shape(stall, "餐盤", PrimitiveType.Cylinder, new Vector3(-.03f, 1.034f, 0),
            new Vector3(.53f, .028f, .72f), plaster);

        switch (food)
        {
            case 0:
                for (int i = 0; i < 4; i++)
                {
                    var pastry = Shape(stall, "長片牛舌餅", PrimitiveType.Sphere,
                        new Vector3(-.04f, 1.079f + i * .021f, (i - 1.5f) * .11f),
                        new Vector3(.46f, .068f, .15f), brass);
                    pastry.transform.localRotation = Quaternion.Euler(0, i * 12 - 18, 0);
                }
                break;
            case 1:
                for (int i = 0; i < 6; i++)
                {
                    Vector3 shrimp = new((i % 2 - .5f) * .16f, 1.10f, (i / 2 - 1) * .16f);
                    Shape(stall, "金黃蝦猴酥", PrimitiveType.Sphere, shrimp,
                        new Vector3(.16f, .094f, .14f), brass);
                    Shape(stall, "蝦尾", PrimitiveType.Sphere, shrimp + new Vector3(.059f, .034f, .025f),
                        new Vector3(.077f, .064f, .092f), red);
                }
                break;
            default:
                foreach (float z in new[] { -.18f, .18f })
                {
                    Shape(stall, "麵茶碗", PrimitiveType.Sphere, new Vector3(-.03f, 1.10f, z),
                        new Vector3(.29f, .20f, .28f), jade);
                    Shape(stall, "芝麻麵茶", PrimitiveType.Cylinder, new Vector3(-.03f, 1.178f, z),
                        new Vector3(.26f, .014f, .25f), brass);
                    for (int i = 0; i < 5; i++)
                        Shape(stall, "芝麻粒", PrimitiveType.Sphere,
                            new Vector3(-.03f + Mathf.Cos(i * 2.4f) * .08f, 1.197f, z + Mathf.Sin(i * 2.4f) * .08f),
                            new Vector3(.021f, .012f, .015f), trim);
                }
                break;
        }
        return stall;
    }

    private ParticleSystem Plume(Transform root, Vector3 position, float yaw)
    {
        Transform frame = Group("灰白油煙", root, position);
        frame.localRotation = Quaternion.Euler(0, yaw, 0);
        var particles = frame.gameObject.AddComponent<ParticleSystem>();
        particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.playOnAwake = false;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3.2f, 4.3f);
        main.startSpeed = 0;
        main.startSize = new ParticleSystem.MinMaxCurve(.53f, .98f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(.65f, .62f, .57f), new Color(.98f, .95f, .89f));
        main.startRotation = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
        main.maxParticles = 160;
        var emission = particles.emission;
        emission.rateOverTime = 31;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = .23f;
        var velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.x = new ParticleSystem.MinMaxCurve(-.25f, .25f);
        velocity.y = new ParticleSystem.MinMaxCurve(.025f, .16f);
        if (yaw == 0)
            velocity.z = new ParticleSystem.MinMaxCurve(-1.71f, -1.13f);
        else if (position.x < 4)
            velocity.z = new ParticleSystem.MinMaxCurve(-.99f, -.73f);
        else
            velocity.z = new ParticleSystem.MinMaxCurve(-1.36f, -1.13f);
        var color = particles.colorOverLifetime;
        color.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(.24f, 0), new GradientAlphaKey(.88f, .16f),
                new GradientAlphaKey(.52f, .72f), new GradientAlphaKey(0, 1) });
        color.color = gradient;
        var size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .55f, 1, 1.2f));
        var renderer = frame.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = smoke;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return particles;
    }

    private static Transform Group(string name, Transform parent, Vector3 position = default)
    {
        var item = new GameObject(name).transform;
        item.SetParent(parent, false);
        item.localPosition = position;
        return item;
    }

    private static GameObject Box(Transform parent, string name, Vector3 point, Vector3 size,
        Material material, bool solid = false) =>
        Shape(parent, name, PrimitiveType.Cube, point, size, material, solid);

    private static GameObject Shape(Transform parent, string name, PrimitiveType type, Vector3 point,
        Vector3 size, Material material, bool solid = false)
    {
        GameObject item = GameObject.CreatePrimitive(type);
        item.name = name;
        item.transform.SetParent(parent, false);
        item.transform.localPosition = point;
        item.transform.localScale = size;
        item.GetComponent<Renderer>().sharedMaterial = material;
        item.GetComponent<Collider>().enabled = solid;
        return item;
    }

    private static Material Paint(string name, Color color, Texture2D map = null, Vector2 scale = default)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = color };
        material.SetFloat("_Smoothness", .16f);
        if (map != null)
        {
            material.mainTexture = map;
            material.mainTextureScale = scale;
        }
        return material;
    }

    private static Texture2D Masonry(bool stone)
    {
        const int width = 192, height = 140;
        int unitX = stone ? 64 : 48;
        int unitY = stone ? 35 : 14;
        var texture = new Texture2D(width, height, TextureFormat.RGB24, true);
        var pixels = new Color32[width * height];
        var random = new System.Random(stone ? 84 : 28);
        Color surface = stone ? new Color(.48f, .42f, .35f) : new Color(.54f, .246f, .16f);
        Color grout = stone ? new Color(.29f, .25f, .21f) : new Color(.44f, .36f, .28f);
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int row = y / unitY;
            int shifted = (x + (row % 2) * unitX / 2) % width;
            int edgeX = shifted % unitX;
            int edgeY = y % unitY;
            bool joint = edgeY < 2 || edgeX < 2;
            float shade = 1 + (float)(random.NextDouble() - .5) * .16f;
            shade += Mathf.Sin((shifted / unitX) * 24.43f + row * 5.88f) * .125f;
            if (edgeY == unitY - 1 || edgeX == unitX - 1) shade *= .76f;
            if (edgeY == 2 || edgeX == 2) shade *= 1.13f;
            Color color = (joint ? grout : surface) * shade;
            pixels[y * width + x] = color;
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    private static Texture2D SoftParticle()
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector2 uv = new Vector2(x, y) / (size - 1);
            float distance = (uv - Vector2.one * .5f).magnitude * 2;
            float noise = Mathf.PerlinNoise(uv.x * 5, uv.y * 5);
            texture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - distance), 1.6f) * noise));
        }
        texture.Apply();
        return texture;
    }
}
