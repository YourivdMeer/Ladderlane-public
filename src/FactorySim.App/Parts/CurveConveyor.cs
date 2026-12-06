using System.Collections.Generic;
using FactorySim.Core;
using Godot;

namespace FactorySim.App.Parts;

/// <summary>
/// 90-degree conveyor bend. The node origin is the centre of the bend at transport height.
/// Seen from above the deck runs from local +X round to local -Z; boxes enter at +X moving
/// towards -Z and leave at -Z moving towards -X.
///
/// Like the straight conveyor nothing really moves. The deck is a fan of static bodies, each
/// reporting a surface velocity along its own tangent; a box crossing from one to the next is
/// steered round the bend. (One body with an angular surface velocity would be simpler, but the
/// physics engine does not carry boxes with it: they stood still on the deck.)
/// </summary>
public partial class CurveConveyor : Node3D
{
    private const float BodyHeight = 0.2f;
    private const int Segments = 12;

    /// <summary>Metres of belt per texture repeat on the centre line; set by the asset generator.</summary>
    private const float StripePeriod = 0.25f;

    private readonly List<(StaticBody3D Body, Vector3 LocalTangent)> _segments = new();
    private bool _running;
    private float _fraction = 1.0f;
    private ConveyorMotion? _motion;
    private readonly List<MeshInstance3D> _rollers = new();
    private StandardMaterial3D? _beltMaterial;
    private float _uvOffset;

    /// <summary>Radius of the centre line of the deck, in metres. Must match the model.</summary>
    public float Radius { get; set; } = 1.0f;

    /// <summary>Deck width, in metres. Must match the model.</summary>
    public float Width { get; set; } = 0.8f;

    /// <summary>Surface speed, in metres per second, at 100 %.</summary>
    public float Speed { get; set; } = 0.6f;

    /// <summary>The share of <see cref="Speed"/> the bend runs at now, 0 to 1; 1 without a speed tag (plan 40).</summary>
    public float SpeedFraction => _fraction;

    /// <summary>Seconds for 0 to 100 % and back with a speed tag; 0 follows the number at once (plan 40).</summary>
    public double RampTime { get; set; }

    /// <summary>
    /// Distance from the spin axis of a conical roller to its top line, at the centre line of the bend, in metres; 0 for a
    /// bend without rollers. Set from the asset parameter "rollerRadius".
    /// </summary>
    public float RollerRadius { get; set; }

    /// <summary>Texture offset of the belt picture, 0 to 1 (for the self-test); 0 without a belt.</summary>
    public float BeltOffset => _uvOffset;

    /// <summary>True if the model has a belt object whose texture scrolls.</summary>
    public bool HasBelt => _beltMaterial is not null;

    /// <summary>Number of rollers in the model.</summary>
    public int RollerCount => _rollers.Count;

    /// <summary>Basis of the first roller (for the self-test); identity without rollers.</summary>
    public Basis FirstRollerBasis => _rollers.Count > 0 ? _rollers[0].Basis : Basis.Identity;

    /// <summary>Name of the model in the library.</summary>
    public string ModelName { get; set; } = "belt_conveyor_curved";

    public bool Running
    {
        get => _running;
        set
        {
            _running = value;
            ApplySurfaceVelocity();
        }
    }

    /// <summary>Bend with a speed tag (plan 40): the share of <see cref="Speed"/> the PLC asks for, through the ramp. A bend only runs forward.</summary>
    public void Drive(ConveyorDirection direction, double fraction)
    {
        _motion ??= new ConveyorMotion();
        _motion.RampTime = RampTime;
        SetPhysicsProcess(true);
        if (_motion.Drive(direction == ConveyorDirection.Backward ? ConveyorDirection.Stopped : direction, fraction))
        {
            ApplyMotion();
        }
    }

    /// <summary>Stops a bend with a speed tag at once, without a ramp (a reset of the scene).</summary>
    public void Halt()
    {
        if (_motion is null)
        {
            return;
        }

        _motion.Halt();
        ApplyMotion();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_motion is not null && _motion.Step(delta))
        {
            ApplyMotion();
        }
    }

    public override void _Ready()
    {
        // Each slice is a box as wide as the deck and as long as the outer edge of the slice,
        // so neighbours overlap a little and leave no gap.
        float slice = Mathf.Pi / 2.0f / Segments;
        float outer = Radius + Width / 2.0f;
        float length = 2.0f * outer * Mathf.Sin(slice / 2.0f) + 0.01f;
        for (int i = 0; i < Segments; i++)
        {
            float angle = slice * (i + 0.5f);
            var body = new StaticBody3D
            {
                Name = $"Segment{i}",
                CollisionLayer = Layers.World,
                CollisionMask = 0,
                PhysicsMaterialOverride = new PhysicsMaterial { Friction = 1.0f },
                Position = new Vector3(Radius * Mathf.Cos(angle), -BodyHeight / 2.0f, -Radius * Mathf.Sin(angle)),
                Rotation = new Vector3(0.0f, angle, 0.0f),      // local X points outwards
            };
            body.AddChild(Shapes.BoxCollider(new Vector3(Width, BodyHeight, length)));
            AddChild(body);

            // Direction of travel at this angle: the derivative of (cos a, 0, -sin a).
            _segments.Add((body, new Vector3(-Mathf.Sin(angle), 0.0f, -Mathf.Cos(angle))));
        }

        // The model is visual only. A Belt object gets its own material so the texture can scroll; conical
        // rollers (Roller_*) each turn about their own local X axis, which the model aims at the centre of the bend.
        Node3D model = Models.Instantiate(ModelName);
        AddChild(model);
        if (model.FindChild("Belt", recursive: true, owned: false) is MeshInstance3D belt)
        {
            _beltMaterial = Models.OwnMaterial(belt);
        }

        foreach (Node child in model.FindChildren("Roller_*", "MeshInstance3D", recursive: true, owned: false))
        {
            _rollers.Add((MeshInstance3D)child);
        }

        SetPhysicsProcess(_motion is not null);
        ApplySurfaceVelocity();
    }

    public override void _Process(double delta)
    {
        if (!_running || (_beltMaterial is null && _rollers.Count == 0))
        {
            return;
        }

        float speed = Speed * _fraction;
        if (_beltMaterial is not null)
        {
            // u rises in the travel direction, like on the straight belt: same rule, same sign.
            _uvOffset = (float)BeltScroll.Advance(_uvOffset, speed, StripePeriod, delta);
            _beltMaterial.Uv1Offset = new Vector3(_uvOffset, 0.0f, 0.0f);
        }

        if (RollerRadius > 0.0f)
        {
            // A positive turn about the local X axis of a roller moves its top in the travel direction.
            float angle = -(float)RollerSpin.Angle(speed, RollerRadius, delta);
            foreach (MeshInstance3D roller in _rollers)
            {
                roller.RotateObjectLocal(Vector3.Right, angle);
            }
        }
    }

    private void ApplyMotion()
    {
        if (_motion is null)
        {
            return;
        }

        _fraction = (float)_motion.Fraction;
        _running = _motion.Running;
        ApplySurfaceVelocity();
    }

    private void ApplySurfaceVelocity()
    {
        if (!IsInsideTree())
        {
            return;
        }

        foreach ((StaticBody3D body, Vector3 localTangent) in _segments)
        {
            body.ConstantLinearVelocity = _running ? GlobalBasis * localTangent * (Speed * _fraction) : Vector3.Zero;
        }
    }
}
