using UnityEngine;

public sealed partial class LukangMaze
{
    private sealed class Visitor
    {
        public Rigidbody Body;
        public Transform Alley;
        public Transform[] Legs;
        public float Lane;
        public float Distance;
        public float Step;
        public int Direction;
    }

    private const int VisitorsPerBranch = 2;
    private const float VisitorStart = 2.55f;
    private const float VisitorEnd = 8.85f;
    private readonly Visitor[] visitors = new Visitor[BranchCount * VisitorsPerBranch];

    private void BuildVisitors()
    {
        Transform crowd = Group("老街散步遊客", transform);
        Material[] clothing = { fabric, jade, plaster, red };
        for (int i = 0; i < visitors.Length; i++)
        {
            Transform visitor = Group("散步遊客 " + (i + 1), crowd);
            var body = visitor.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var collider = visitor.gameObject.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0, .75f, 0);
            collider.height = 1.5f;
            collider.radius = .24f;

            Transform model = Group("遊客模型", visitor);
            Transform[] legs = Person(model, 1.19f, clothing[i % clothing.Length], false);
            if (i % 2 == 0)
            {
                Box(model, "背包", new Vector3(0, .99f, -.17f), new Vector3(.27f, .34f, .17f), wood);
                Box(model, "背包外袋", new Vector3(0, .91f, -.267f), new Vector3(.21f, .18f, .044f), trim);
            }
            else
            {
                Shape(model, "帽簷", PrimitiveType.Cylinder, new Vector3(0, 1.43f, .025f),
                    new Vector3(.37f, .018f, .36f), brass);
                Shape(model, "帽冠", PrimitiveType.Sphere, new Vector3(0, 1.46f, .025f),
                    new Vector3(.25f, .13f, .25f), brass);
            }

            visitors[i] = new Visitor
            {
                Body = body,
                Alley = branches[i / VisitorsPerBranch],
                Legs = legs,
                Lane = i % 2 == 0 ? -.66f : .66f
            };
        }
    }

    private void ResetVisitors()
    {
        for (int i = 0; i < visitors.Length; i++)
        {
            Visitor visitor = visitors[i];
            visitor.Distance = 3.35f + (i * 1.81f + round * 1.2f + leg * 1.35f) % 4.9f;
            visitor.Direction = i % 2 == 0 ? -1 : 1;
            visitor.Step = 0;
            var position = visitor.Alley.TransformPoint(visitor.Lane, 0, visitor.Distance);
            visitor.Body.transform.SetPositionAndRotation(position, VisitorRotation(visitor));
            PoseVisitor(visitor, false);
        }
    }

    private void UpdateVisitors(float dt)
    {
        foreach (Visitor visitor in visitors)
        {
            float candidate = visitor.Distance + visitor.Direction * .88f * dt / AlleyScale;
            Vector3 next = visitor.Alley.TransformPoint(visitor.Lane, 0, candidate);
            Vector3 separation = next - rider.transform.position;
            separation.y = 0;
            if (separation.sqrMagnitude < .62f * .62f)
            {
                PoseVisitor(visitor, false);
                continue;
            }

            visitor.Distance = Mathf.Clamp(candidate, VisitorStart, VisitorEnd);
            if (visitor.Distance <= VisitorStart) visitor.Direction = 1;
            if (visitor.Distance >= VisitorEnd) visitor.Direction = -1;
            visitor.Body.position = visitor.Alley.TransformPoint(visitor.Lane, 0, visitor.Distance);
            visitor.Body.rotation = VisitorRotation(visitor);
            visitor.Step = Mathf.Repeat(visitor.Step + dt * 8.5f, 2 * Mathf.PI);
            PoseVisitor(visitor, true);
        }
    }

    private static Quaternion VisitorRotation(Visitor visitor) => visitor.Alley.rotation *
        Quaternion.Euler(0, visitor.Direction > 0 ? 0 : 180, 0);

    private static void PoseVisitor(Visitor visitor, bool walking)
    {
        float swing = walking ? Mathf.Sin(visitor.Step) * 22f : 0;
        visitor.Legs[0].localRotation = Quaternion.Euler(swing, 0, 0);
        visitor.Legs[1].localRotation = Quaternion.Euler(-swing, 0, 0);
    }
}
