using Godot;
using System.Linq;

namespace MazeBots;

public partial class RayFanSensor : Node3D, IObservation
{
    [Export] public int NumRays = 16;
    [Export] public float RayLength = 10.0f;

    /// Cast height above the node origin, so rays clear the floor collider.
    [Export] public float RayHeight = 0.5f;

    /// 1-based physics layer numbers, one observation channel each. Array position IS the
    /// channel index, so reordering permutes the observation and invalidates checkpoints.
    /// Defaults to world, enemy, trap -- the latter two are reserved and read zero until
    /// those layers are populated, because widening the observation later forces a retrain.
    [Export] public Godot.Collections.Array<int> ClassLayers = new() { 1, 3, 5 };

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("observation");
    }

    /// Unit directions for a full ring in the XZ plane, ray 0 along body forward (-Z) and
    /// advancing clockwise. A ring rather than a cone: the plant is holonomic, so a forward
    /// cone would leave a blind spot the agent can move straight into.
    public static Vector3[] RayDirections(int numRays)
    {
        var directions = new Vector3[numRays];
        for (int rayIndex = 0; rayIndex < numRays; rayIndex++)
        {
            float angle = Mathf.Tau * rayIndex / numRays;
            directions[rayIndex] = new Vector3(Mathf.Sin(angle), 0f, -Mathf.Cos(angle));
        }
        return directions;
    }

    /// One channel per class layer: proximity in [0,1] in the channel matching the hit layer,
    /// zero elsewhere. A miss (hitLayerNumber 0) is all-zero, which is the neutral input.
    public static float[] EncodeHit(float distance, float rayLength, int hitLayerNumber, int[] classLayers)
    {
        var encoded = new float[classLayers.Length];
        if (hitLayerNumber == 0)
        {
            return encoded;
        }

        int channel = System.Array.IndexOf(classLayers, hitLayerNumber);
        if (channel < 0)
        {
            return encoded;
        }

        encoded[channel] = 1.0f - Mathf.Clamp(distance / rayLength, 0.0f, 1.0f);
        return encoded;
    }

    public Observation GetObservation()
    {
        int[] classLayers = ClassLayers.ToArray();
        uint collisionMask = CollisionMaskFor(classLayers);
        var values = new float[NumRays * classLayers.Length];

        Vector3 origin = GlobalPosition + Vector3.Up * RayHeight;
        PhysicsDirectSpaceState3D spaceState = GetWorld3D().DirectSpaceState;
        Vector3[] directions = RayDirections(NumRays);

        for (int rayIndex = 0; rayIndex < directions.Length; rayIndex++)
        {
            Vector3 worldDirection = GlobalTransform.Basis * directions[rayIndex];
            var query = PhysicsRayQueryParameters3D.Create(
                origin, origin + worldDirection * RayLength, collisionMask);
            Godot.Collections.Dictionary hit = spaceState.IntersectRay(query);

            float[] encoded = hit.Count == 0
                ? new float[classLayers.Length]
                : EncodeHit(
                    origin.DistanceTo((Vector3)hit["position"]),
                    RayLength,
                    LayerNumberOf(hit, classLayers),
                    classLayers);

            encoded.CopyTo(values, rayIndex * classLayers.Length);
        }

        return new Observation(ObservationKind.Rays, values);
    }

    private static uint CollisionMaskFor(int[] classLayers)
    {
        uint mask = 0;
        foreach (int layerNumber in classLayers)
        {
            mask |= 1u << (layerNumber - 1);
        }
        return mask;
    }

    private static int LayerNumberOf(Godot.Collections.Dictionary hit, int[] classLayers)
    {
        var collider = hit["collider"].As<CollisionObject3D>();
        if (collider is null)
        {
            return 0;
        }

        // First matching class wins, so a body on several classified layers encodes
        // deterministically rather than depending on bit order.
        foreach (int layerNumber in classLayers)
        {
            if ((collider.CollisionLayer & (1u << (layerNumber - 1))) != 0)
            {
                return layerNumber;
            }
        }
        return 0;
    }
}
