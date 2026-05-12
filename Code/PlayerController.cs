using Sandbox;

public sealed class PlayerController : Component
{
    [Property] public CharacterController Body { get; set; }
    [Property] public CameraComponent Eyes { get; set; }

    private Angles _lookAngles;

    protected override void OnUpdate()
    {
        if ( !Eyes.IsValid() || !Body.IsValid() ) return;

        _lookAngles += Input.AnalogLook;
        _lookAngles.pitch = _lookAngles.pitch.Clamp( -89f, 89f );
        Eyes.Transform.LocalRotation = _lookAngles.ToRotation();

        var forward = Eyes.Transform.Rotation.Forward.WithZ( 0 ).Normal;
        var left    = Eyes.Transform.Rotation.Left.WithZ( 0 ).Normal;

        var moveDir = (forward * Input.AnalogMove.x) + (left * Input.AnalogMove.y);

        Body.Velocity = moveDir * 250f;
        if ( !Body.IsOnGround )
        {
            Body.Velocity += Vector3.Down * 800f * Time.Delta;
        }

        Body.Move();
    }
}
