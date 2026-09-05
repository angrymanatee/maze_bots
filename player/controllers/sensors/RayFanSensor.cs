using Godot;
using System.Linq;

namespace MazeBots;

public partial class RayFanSensor : Node3D, IObservation
{
    [Export] public bool Enabled = true;

    [Export] public int NumRays = 16;
    [Export] public float RayLength = 10.0f;

    /// Cast height above the node origin, so rays clear the floor collider. Must also
    /// sit strictly *inside* the sensor bodies of flat hazards, not on their top face:
    /// SpikeTrap's is 0.5 m tall from the floor, and casting at exactly 0.5 made the
    /// rays tangent to it, so the trap channel silently read zero.
    [Export] public float RayHeight = 0.25f;

    /// 1-based physics layer numbers, one observation channel each. Array position IS the
    /// channel index, so reordering permutes the observation and invalidates checkpoints.
    /// Defaults to world, enemy, trap -- the latter two are reserved and read zero until
    /// those layers are populated, because widening the observation later forces a retrain.
    [Export] public Godot.Collections.Array<int> ClassLayers = new() { 1, 3, 5 };

    /// Runtime-only, and not [Tool]: C# tool scripts need editor assembly reloads and can
    /// take the editor down on an exception, and this project is edited from the editor
    /// concurrently. Defaults false so headless training allocates no mesh.
    [Export] public bool DebugDraw = false;

    private MeshInstance3D debugMesh;

    private static readonly Color MissColour = new(0.3f, 0.3f, 0.3f, 0.35f);
    private static readonly Color[] ClassColours =
    {
        new(1f, 1f, 1f),        // world
        new(1f, 0.55f, 0.1f),   // enemy
        new(1f, 0.2f, 0.2f),    // trap
    };

    public override void _Ready()
    {
        base._Ready();
        Enabled = RLConfig.GetBool("ray_fan_sensor", "enabled", Enabled);
        NumRays = RLConfig.GetInt("ray_fan_sensor", "num_rays", NumRays);
        RayLength = RLConfig.GetFloat("ray_fan_sensor", "ray_length", RayLength);
        RayHeight = RLConfig.GetFloat("ray_fan_sensor", "ray_height", RayHeight);
        DebugDraw = RLConfig.GetBool("ray_fan_sensor", "debug_draw", DebugDraw);
        if (!Enabled)
        {
            return;
        }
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

        var worldDirections = new Vector3[NumRays];
        var hitDistances = new float[NumRays];
        var hitChannels = new int[NumRays];

        for (int rayIndex = 0; rayIndex < directions.Length; rayIndex++)
        {
            Vector3 worldDirection = GlobalTransform.Basis * directions[rayIndex];
            worldDirections[rayIndex] = worldDirection;
            hitChannels[rayIndex] = -1;

            var query = PhysicsRayQueryParameters3D.Create(
                origin, origin + worldDirection * RayLength, collisionMask);
            Godot.Collections.Dictionary hit = spaceState.IntersectRay(query);

            // values is zero-initialised, so a miss needs no write -- all-zero is the encoding.
            if (hit.Count == 0)
            {
                continue;
            }

            float distance = origin.DistanceTo((Vector3)hit["position"]);
            int layerNumber = LayerNumberOf(hit, classLayers);
            EncodeHit(distance, RayLength, layerNumber, classLayers)
                .CopyTo(values, rayIndex * classLayers.Length);

            hitDistances[rayIndex] = distance;
            hitChannels[rayIndex] = System.Array.IndexOf(classLayers, layerNumber);
        }

        if (DebugDraw)
        {
            DrawDebugFan(origin, worldDirections, hitDistances, hitChannels);
        }
        else
        {
            ClearDebugMesh();
        }

        return new Observation(ObservationKind.Rays, values);
    }

    private MeshInstance3D EnsureDebugMesh()
    {
        if (debugMesh is not null)
        {
            return debugMesh;
        }

        debugMesh = new MeshInstance3D
        {
            Mesh = new ImmediateMesh(),
            // ImmediateMesh vertices are mesh-local, but this sensor rotates with the player.
            // TopLevel detaches the mesh from the parent transform so world-space hit points
            // can be fed straight in, instead of counter-rotating against the rays.
            TopLevel = true,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                // Without this the per-vertex colours are discarded and every ray draws white.
                VertexColorUseAsAlbedo = true,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            },
        };
        AddChild(debugMesh);
        debugMesh.GlobalTransform = Transform3D.Identity;
        return debugMesh;
    }

    private void DrawDebugFan(Vector3 origin, Vector3[] worldDirections, float[] hitDistances, int[] hitChannels)
    {
        var mesh = (ImmediateMesh)EnsureDebugMesh().Mesh;
        mesh.ClearSurfaces();
        mesh.SurfaceBegin(Mesh.PrimitiveType.Lines);
        for (int rayIndex = 0; rayIndex < worldDirections.Length; rayIndex++)
        {
            bool isHit = hitChannels[rayIndex] >= 0;
            float length = isHit ? hitDistances[rayIndex] : RayLength;
            Color colour = isHit
                ? ClassColours[hitChannels[rayIndex] % ClassColours.Length]
                : MissColour;

            mesh.SurfaceSetColor(colour);
            mesh.SurfaceAddVertex(origin);
            mesh.SurfaceSetColor(colour);
            mesh.SurfaceAddVertex(origin + worldDirections[rayIndex] * length);
        }
        mesh.SurfaceEnd();
    }

    private void ClearDebugMesh()
    {
        if (debugMesh is null)
        {
            return;
        }
        // QueueFree() alone doesn't unparent until the engine's end-of-frame delete-queue
        // flush, so it would still show up in GetChildren() until then. Detach now, free later.
        RemoveChild(debugMesh);
        debugMesh.QueueFree();
        debugMesh = null;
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
