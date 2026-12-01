using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class LukangMaze : MonoBehaviour
{
    private static readonly string[] Foods = { "牛舌餅", "蝦猴酥", "麵茶" };
    private static readonly string[] GrannyLines =
    {
        "少年仔，對倒手爿行，轉彎了閣看煙。", "少年仔，直直行，轉彎了閣看煙。",
        "少年仔，對正手爿行，轉彎了閣看煙。"
    };
    private static readonly Color Accent = new(.96f, .77f, .51f);
    private static readonly Vector3 Spawn = new(0, .04f, -9.5f);
    private static readonly Vector3 GrannyPosition = new(-1.01f, 0, -2.2f);
    private const int BranchCount = 3;
    private const float EyeHeight = 1.63f;
    private const float WalkSpeed = 1.8f;
    private const float StepLength = .58f;
    private static readonly Vector3 StallPosition = new(8.29f, 0, 10.28f);
    private const float BranchEnd = 7.35f;
    private const float BendStart = 8.9f;
    private const float BendEnd = 11.5f;
    private const float AlleyScale = 1.3f;
    private const int LegsPerFood = 3;
    private const float TimeLimit = 360f;
    private const float CollisionPenalty = 2f;
    private const float ExitLine = 13.55f;

    [SerializeField] private AudioClip[] grannyVoices = new AudioClip[3];
    [SerializeField] private bool squareStreet = true;
    private readonly Transform[] branches = new Transform[BranchCount];
    private readonly ParticleSystem[,] plumes = new ParticleSystem[BranchCount, 4];
    private readonly Transform[] foodStalls = new Transform[BranchCount];
    private readonly Transform[] branchCaps = new Transform[BranchCount];
    private readonly int[,] routes = new int[Foods.Length, LegsPerFood];
    private readonly float[] smokePhases = new float[BranchCount];
    private ParticleSystem wallScent;
    private Transform exitWalk;
    private CharacterController rider;
    private Transform eyes;
    private Transform oncoming;
    private Rigidbody trafficBody;
    private AudioSource sound;
    private AudioClip bell;
    private AudioClip scrape;
    private float speed, trafficTime, impact, hintTime, messageTime, fade, timeLeft, contactGrace;
    private float strideDistance, gaitWeight;
    private int round, leg, exitBranch, loops, scrapes, pendingBranch = -1;
    private bool finished, timedOut, crossing, transitioning, hasRoutes;
    private bool Escaping => round == Foods.Length;
    private bool NearFood => !Escaping && leg == LegsPerFood - 1;
    private string message;
    private GUIStyle label;
    private Texture2D white;

    private void Start()
    {
        bell = MakeTone("Bicycle bell", 930f, .32f, false);
        scrape = MakeTone("Brick scrape", 85f, .14f, true);
        if (squareStreet)
        {
            BuildSquareWorld();
            return;
        }
        BuildWorld();
        Restart();
    }

    private void Restart()
    {
        ShuffleRoutes();
        round = leg = loops = scrapes = 0;
        crossing = transitioning = finished = timedOut = false;
        timeLeft = TimeLimit;
        fade = 0;
        ResetJunction("限時收齊三樣食物，再走出九曲巷。");
    }

    private void ShuffleRoutes()
    {
        for (int i = 0; i < Foods.Length; i++)
        {
            routes[i, 0] = i == 0 && hasRoutes
                ? (routes[i, 0] + Random.Range(1, BranchCount)) % BranchCount
                : Random.Range(0, BranchCount);
            for (int j = 1; j < LegsPerFood; j++)
                routes[i, j] = (routes[i, j - 1] + Random.Range(1, BranchCount)) % BranchCount;
        }
        exitBranch = (routes[Foods.Length - 1, LegsPerFood - 1] + Random.Range(1, BranchCount)) % BranchCount;
        hasRoutes = true;
    }

    private void ResetJunction(string notice)
    {
        rider.enabled = false;
        rider.transform.SetPositionAndRotation(world.TransformPoint(Spawn), world.rotation);
        rider.enabled = true;
        speed = hintTime = impact = trafficTime = strideDistance = gaitWeight = contactGrace = 0;
        eyes.localPosition = Vector3.up * EyeHeight;
        eyes.localRotation = Quaternion.Euler(4, 0, 0);
        crossing = false;
        oncoming.SetPositionAndRotation(world.TransformPoint(new Vector3(.10f, 0, -4.6f)),
            world.rotation * Quaternion.Euler(0, 180, 0));
        BuildTrafficAppearance();
        ResetVisitors();
        int correctBranch = CorrectBranch();
        if (NearFood)
            foodStalls[round].SetParent(branches[correctBranch], false);
        exitWalk.SetParent(branches[exitBranch], false);
        exitWalk.gameObject.SetActive(Escaping);
        wallScent.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        wallScent.transform.SetParent(branches[correctBranch], false);
        wallScent.Simulate(4f, false, true);
        wallScent.Play(false);
        for (int i = 0; i < BranchCount; i++)
        {
            branchCaps[i].gameObject.SetActive(!Escaping || i != exitBranch);
            foodStalls[i].gameObject.SetActive(NearFood && i == round);
            smokePhases[i] = Random.Range(0f, 2 * Mathf.PI);
            for (int segment = 0; segment < plumes.GetLength(1); segment++)
            {
                var plume = plumes[i, segment];
                plume.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                bool correct = i == correctBranch;
                var emission = plume.emission;
                emission.rateOverTime = correct ? 29 : 26;
                var velocity = plume.velocityOverLifetime;
                velocity.y = correct ? new ParticleSystem.MinMaxCurve(.025f, .16f) :
                    new ParticleSystem.MinMaxCurve(.16f, .34f);
                var noise = plume.noise;
                noise.enabled = !correct;
                noise.strength = .34f;
                plume.Simulate(4f, false, true);
                plume.Play(false);
            }
        }
        Show(notice, 4);
    }

    private int CorrectBranch() => Escaping ? exitBranch : routes[round, leg];

    private bool ConsumeTime(float elapsed)
    {
        timeLeft = Mathf.Max(0, timeLeft - elapsed);
        if (timeLeft > 0) return true;
        timedOut = true;
        transitioning = false;
        speed = fade = 0;
        return false;
    }

    private void CheckContact(bool touching, float dt)
    {
        if (!touching)
        {
            contactGrace = Mathf.Max(0, contactGrace - dt);
            return;
        }
        bool newContact = contactGrace <= 0;
        contactGrace = .18f;
        if (!newContact) return;
        scrapes++;
        impact = .42f;
        sound.PlayOneShot(scrape, .27f);
        Show("碰撞  −2 秒", 1.5f);
        ConsumeTime(CollisionPenalty);
    }

    private float ScentStrength()
    {
        Vector3 source = branches[CorrectBranch()].TransformPoint(0, 1.5f, 4.6f);
        return Mathf.Clamp01(1 - Vector3.Distance(source, eyes.position) / 20f);
    }

    private void UpdateSmoke()
    {
        int correct = CorrectBranch();
        for (int branch = 0; branch < BranchCount; branch++)
        {
            if (branch == correct) continue;
            for (int segment = 0; segment < plumes.GetLength(1); segment++)
            {
                var emission = plumes[branch, segment].emission;
                float wave = Mathf.Sin(Time.time * 1.95f + smokePhases[branch] - segment * 1.1f);
                emission.rateOverTime = 27 + wave * 15;
            }
        }
    }

    private void Update()
    {
        if (squareStreet)
        {
            UpdateSquareStreet();
            return;
        }
        var keys = Keyboard.current;
        var pad = Gamepad.current;
        if (keys?.rKey.wasPressedThisFrame == true || pad?.startButton.wasPressedThisFrame == true)
            Restart();
        float dt = Time.deltaTime;
        if (finished || timedOut || !ConsumeTime(dt)) return;
        if (transitioning)
        {
            fade = Mathf.MoveTowards(fade, 1, dt * 3.8f);
            if (fade >= 1) ResolveExit();
            return;
        }
        fade = Mathf.MoveTowards(fade, 0, dt * 2.5f);

        MoveWithInput(keys, pad, dt);
        if (timedOut) return;

        impact = Mathf.MoveTowards(impact, 0, dt * 2.9f);
        messageTime -= dt;
        hintTime -= dt;
        if (keys?.spaceKey.wasPressedThisFrame == true || keys?.eKey.wasPressedThisFrame == true ||
            pad?.leftTrigger.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true)
            AskForDirections();

        UpdateTraffic(dt);
        UpdateVisitors(dt);
        UpdateSmoke();
        for (int i = 0; i < BranchCount; i++)
        {
            Vector3 local = branches[i].InverseTransformPoint(rider.transform.position);
            if (Escaping && i == exitBranch)
            {
                if (local.x > ExitLine && Mathf.Abs(local.z - StallPosition.z) < 1.38f)
                {
                    finished = true;
                    speed = 0;
                }
                continue;
            }
            if (NearFood && i == CorrectBranch()) continue;
            if (local.x < BranchEnd || local.z < BendStart || local.z > BendEnd) continue;
            pendingBranch = i;
            transitioning = true;
            break;
        }
    }

    private void MoveWithInput(Keyboard keys, Gamepad pad, float dt, bool penalize = true)
    {
        bool left = keys?.aKey.isPressed == true || keys?.leftArrowKey.isPressed == true;
        bool right = keys?.dKey.isPressed == true || keys?.rightArrowKey.isPressed == true;
        bool forward = keys?.wKey.isPressed == true || keys?.upArrowKey.isPressed == true;
        bool back = keys?.sKey.isPressed == true || keys?.downArrowKey.isPressed == true ||
            pad?.buttonWest.isPressed == true;
        bool brake = keys?.spaceKey.isPressed == true || pad?.leftTrigger.isPressed == true;
        float steer = left == right ? (pad?.leftStick.x.ReadValue() ?? 0) : left ? -1 : 1;
        float throttle = forward ? 1 : pad?.rightTrigger.ReadValue() ?? 0;
        float desiredSpeed = brake ? 0 : back ? -.95f : throttle * WalkSpeed;
        speed = Mathf.MoveTowards(speed, desiredSpeed, dt * (brake ? 14f : 3.9f));
        rider.transform.Rotate(0, steer * 102f * dt, 0);

        float attemptedSpeed = Mathf.Abs(speed);
        Vector3 previousPosition = rider.transform.position;
        var collision = MoveWalker((rider.transform.forward * speed + Vector3.down * 2f) * dt);
        Vector3 travelled = rider.transform.position - previousPosition;
        travelled.y = 0;
        UpdateWalkingView(travelled.magnitude, dt);
        bool touching = (collision & CollisionFlags.Sides) != 0 && attemptedSpeed > .08f;
        if (touching) speed *= .48f;
        if (penalize) CheckContact(touching, dt);
    }

    private CollisionFlags MoveWalker(Vector3 displacement)
    {
        int steps = Mathf.Max(1, Mathf.CeilToInt(displacement.magnitude / .08f));
        Vector3 step = displacement / steps;
        CollisionFlags collisions = CollisionFlags.None;
        for (int i = 0; i < steps; i++)
            collisions |= rider.Move(squareStreet ? AllowPlayerStepPastCrowd(step) : step);
        return collisions;
    }

    private void UpdateWalkingView(float distance, float dt)
    {
        float strideSpeed = distance / Mathf.Max(dt, .0001f);
        gaitWeight = Mathf.MoveTowards(gaitWeight, Mathf.Clamp01(strideSpeed / WalkSpeed), dt * 5f);
        strideDistance = Mathf.Repeat(strideDistance + distance, StepLength * 2);
        float phase = strideDistance / StepLength * Mathf.PI;
        float sway = Mathf.Sin(phase);
        float bob = Mathf.Cos(phase * 2);
        float bobAmount = squareStreet ? .007f : .034f;
        float swayAmount = squareStreet ? 0 : .022f;
        eyes.localPosition = new Vector3(sway * swayAmount * gaitWeight, EyeHeight + bob * bobAmount * gaitWeight, 0);
        eyes.localRotation = squareStreet ? Quaternion.Euler(4, 0, 0) :
            Quaternion.Euler(4 + bob * .6f * gaitWeight, 0, sway * .85f * gaitWeight);
    }

    private void UpdateTraffic(float dt)
    {
        float playerZ = world.InverseTransformPoint(rider.transform.position).z;
        if (!crossing && playerZ > -8.25f && playerZ < -5f)
        {
            crossing = true;
            Show(round == 1 ? "撐傘遊客迎面而來，減速靠邊。" : "前方有木攤車，減速靠邊會車。", 4);
        }
        if (!crossing) return;
        trafficTime += dt;
        Vector3 position = new(.10f, 0, -4.6f - trafficTime * .94f / AlleyScale);
        if (position.z < -11.4f)
        {
            oncoming.gameObject.SetActive(false);
            return;
        }
        trafficBody.position = world.TransformPoint(position);
    }

    private bool CanAsk() => Vector3.Distance(rider.transform.position, world.TransformPoint(GrannyPosition)) < 2.4f;

    private bool CanCollect()
    {
        if (!NearFood) return false;
        Vector3 local = branches[CorrectBranch()].InverseTransformPoint(rider.transform.position);
        return local.x > BranchEnd && Mathf.Abs(local.z - StallPosition.z) < 1.05f;
    }

    private void AskForDirections()
    {
        if (CanCollect())
        {
            pendingBranch = CorrectBranch();
            transitioning = true;
            sound.PlayOneShot(bell, .42f);
            return;
        }
        if (!CanAsk())
        {
            sound.PlayOneShot(bell, .3f);
            return;
        }
        hintTime = 8;
        int direction = CorrectBranch();
        if (grannyVoices.Length > direction && grannyVoices[direction] != null)
        {
            sound.clip = grannyVoices[direction];
            sound.Play();
        }
        else sound.PlayOneShot(bell, .3f);
    }

    private void ResolveExit()
    {
        transitioning = false;
        if (pendingBranch != CorrectBranch())
        {
            loops++;
            ResetJunction("鬼打牆！你又回到同一個路口。");
            return;
        }
        if (!NearFood)
        {
            leg++;
            ResetJunction("穿過一個岔口。循著隔牆飄來的香氣繼續找。");
            return;
        }
        string found = Foods[round];
        round++;
        leg = 0;
        ResetJunction(Escaping ? "三樣都收齊了！循著煙找到亮著燈的出口。" :
            "收集到" + found + "！跟著油煙去找下一道。");
    }

    private void Show(string text, float duration)
    {
        message = text;
        messageTime = duration;
    }

    private static AudioClip MakeTone(string name, float frequency, float length, bool noisy)
    {
        const int rate = 22050;
        float[] samples = new float[Mathf.CeilToInt(rate * length)];
        var random = new System.Random(125);
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)rate;
            float wave = Mathf.Sin(t * frequency * Mathf.PI * 2);
            float texture = noisy ? (float)random.NextDouble() * 2 - 1 : Mathf.Sin(t * frequency * 13.7f);
            samples[i] = (wave * .25f + texture * .28f) * Mathf.Min(1, t * 200) * Mathf.Exp(-5 * t / length);
        }
        AudioClip clip = AudioClip.Create(name, samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void OnGUI()
    {
        if (rider == null || (squareStreet && !squareReady)) return;
        if (label == null)
        {
            Font font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft JhengHei", "PingFang TC", "Noto Sans CJK TC", "Arial Unicode MS" }, 24);
            label = new GUIStyle(GUI.skin.label) { font = font, alignment = TextAnchor.MiddleLeft };
            white = Texture2D.whiteTexture;
        }

        float scale = Mathf.Clamp(Mathf.Min(Screen.width / 960f, Screen.height / 520f), .32f, 1.4f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        float width = Screen.width / scale;
        float height = Screen.height / scale;
        if (squareStreet)
        {
            DrawSquareStreet(width, height);
            return;
        }
        Color ink = new(.074f, .056f, .052f, .94f);
        Color paper = new(.99f, .92f, .81f);
        Color scent = Accent;

        Fill(new Rect(23, 22, 356, 142), ink);
        Fill(new Rect(23, 22, 356, 3), scent);
        Text(new Rect(41, 32, 320, 26), "鹿港老街  /  九曲巷", 17, paper, true);
        Text(new Rect(41, 59, 320, 36), "聞香尋路", 30, Color.white, true);
        string objective = Escaping ? "找到出口    已收集 3 / 3" : $"尋找 {Foods[round]}    已收集 {round} / 3";
        Text(new Rect(41, 100, 320, 26), objective, 19, scent, true);
        Text(new Rect(41, 129, 180, 24),
            Escaping ? "循煙找出口" : $"第 {leg + 1} / {LegsPerFood} 段  ·  隔牆香氣", 14, paper);
        Fill(new Rect(225, 138, 132, 6), new Color(.32f, .23f, .19f));
        Fill(new Rect(225, 138, 132 * ScentStrength(), 6), scent);

        int seconds = Mathf.CeilToInt(timeLeft);
        Color timerColor = timeLeft <= 30 ? new Color(1f, .49f, .37f) : paper;
        Fill(new Rect(width - 229, 22, 206, 82), ink);
        Text(new Rect(width - 215, 28, 180, 33), $"剩餘 {seconds / 60:00}:{seconds % 60:00}", 24, timerColor, true);
        Text(new Rect(width - 215, 64, 180, 25), $"鬼打牆 {loops}   ·   碰撞 {scrapes}", 16, paper);

        Fill(new Rect(23, height - 56, width - 46, 34), ink);
        string controls = Gamepad.current == null
            ? "W 前進   ·   A / D 轉身   ·   S 後退   ·   空白鍵 停步   ·   E 互動   ·   R 重來"
            : "RT 前進   ·   左搖桿 轉身   ·   X 後退   ·   LT 停步   ·   A 互動   ·   Start 重來";
        Text(new Rect(36, height - 56, width - 72, 34), controls, 16, paper);

        if (!finished && !timedOut && CanCollect())
        {
            Fill(new Rect(width * .5f - 245, height - 109, 490, 36), ink);
            string interact = Gamepad.current == null ? "E" : "A";
            Text(new Rect(width * .5f - 235, height - 109, 470, 36),
                $"按 {interact} 收集{Foods[round]}", 19, scent, true, true);
        }
        else if (hintTime > 0)
        {
            Fill(new Rect(width * .5f - 335, height - 146, 670, 68), ink);
            Vector3 hintTarget = branches[CorrectBranch()].TransformPoint(0, 0, 6);
            Vector3 delta = hintTarget - rider.transform.position;
            delta.y = 0;
            float angle = Vector3.SignedAngle(rider.transform.forward, delta, Vector3.up);
            string arrow = Mathf.Abs(angle) > 145 ? "↓" : angle < -27 ? "←" : angle > 27 ? "→" : "↑";
            Text(new Rect(width * .5f - 318, height - 141, 622, 56),
                $"{arrow}  阿嬤｜{GrannyLines[CorrectBranch()]}", 19, paper, true);
        }
        else if (CanAsk() || messageTime > 0)
        {
            Fill(new Rect(width * .5f - 245, height - 109, 490, 36), ink);
            Text(new Rect(width * .5f - 235, height - 109, 470, 36),
                messageTime > 0 && (impact > 0 || !CanAsk()) ? message : "阿嬤在門口  ·  按互動鍵問路",
                17, paper, centered: true);
        }

        if (impact > 0) Fill(new Rect(0, 0, width, height), new Color(.7f, .21f, .12f, impact * .3f));
        if (fade > 0) Fill(new Rect(0, 0, width, height), new Color(.075f, .045f, .04f, fade));
        if (!finished && !timedOut) return;

        Fill(new Rect(0, 0, width, height), new Color(.07f, .04f, .035f, .78f));
        var card = new Rect(width / 2 - 236, height / 2 - 107, 472, 214);
        Fill(card, ink);
        Fill(new Rect(card.x, card.y, card.width, 3), Accent);
        Text(new Rect(card.x, card.y + 23, card.width, 51), finished ? "成功走出九曲巷" : "時間到", 36, paper, true, true);
        Text(new Rect(card.x, card.y + 81, card.width, 30),
            finished ? "牛舌餅、蝦猴酥、麵茶都帶出來了" : $"已收集 {round} / 3 樣食物",
            22, Color.white, centered: true);
        Text(new Rect(card.x, card.y + 118, card.width, 28),
            $"剩餘 {seconds / 60:00}:{seconds % 60:00}  ·  碰撞扣時 {scrapes * CollisionPenalty:0} 秒",
            17, paper, centered: true);
        Text(new Rect(card.x, card.y + 165, card.width, 28), "按 R 或 Start 再走一趟", 17, Accent, centered: true);
    }

    private void Fill(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, white);
        GUI.color = previous;
    }

    private void Text(Rect rect, string text, int size, Color color, bool bold = false, bool centered = false)
    {
        label.fontSize = size;
        label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        label.normal.textColor = color;
        label.alignment = centered ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
        GUI.Label(rect, text, label);
    }
}
