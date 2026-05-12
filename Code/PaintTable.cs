using Sandbox;
using System;
using System.Linq;

public sealed class PaintTable : Component, Component.ITriggerListener
{
    [Header( "References" )]
    [Property] public CameraComponent PlayerCamera { get; set; }
    [Property] public CameraComponent DeskCamera   { get; set; }

    [Header( "Paint Brush Visuals" )]
    [Property] public GameObject    PaintBrush       { get; set; }
    [Property] public ModelRenderer BrushTipRenderer { get; set; }

    [Header( "Tool Settings" )]
    [Property] public float HoverOffset { get; set; } = 2.0f;

    [Header( "Desk Settings" )]
    [Property] public Vector3 DeskSpawnPosition { get; set; } = Vector3.Zero;
    [Property] public string  InteractKey       { get; set; } = "use";

    public enum PaintTool { Select, Brush }
    [Property] public PaintTool CurrentTool { get; private set; } = PaintTool.Select;

    public bool IsActive { get; private set; } = false;

    private PaintableModel   _currentModel;
    private PaintPot         _selectedPot;
    private PlayerController _playerController;
    private bool             _playerInRange = false;
    private float            _miniDistance  = 25f;

    protected override void OnStart()
    {
        // Auto-select the first paintable model in the scene
        _currentModel = Scene.GetAllComponents<PaintableModel>().FirstOrDefault();

        // Always enter paint mode immediately for testing
        EnterPaintMode();
    }

    protected override void OnUpdate()
    {
        if ( IsProxy ) return;

        if ( !IsActive ) return;

        Mouse.Visibility = Input.Down( "attack2" ) ? MouseVisibility.Hidden : MouseVisibility.Visible;

        HandleToolSwitching();
        HandleInteraction();
    }

    public void OnTriggerEnter( Collider other )
    {
        if ( other.GameObject.Root.Components.Get<PlayerController>() is not null ) _playerInRange = true;
    }

    public void OnTriggerExit( Collider other )
    {
        if ( other.GameObject.Root.Components.Get<PlayerController>() is not null ) _playerInRange = false;
    }

    private void HandleToolSwitching()
    {
        if ( Input.Pressed( "slot1" ) ) CurrentTool = PaintTool.Select;
        if ( Input.Pressed( "slot2" ) ) CurrentTool = PaintTool.Brush;

        if ( PaintBrush.IsValid() )
            PaintBrush.Enabled = (CurrentTool == PaintTool.Brush && IsActive);
    }

    private void HandleInteraction()
    {
        if ( !DeskCamera.IsValid() ) return;

        var ray = DeskCamera.ScreenPixelToRay( Mouse.Position );
        var tr  = Scene.Trace.Ray( ray, 5000f ).Size( 1.0f ).IgnoreGameObjectHierarchy( PaintBrush ).Run();

        if ( PaintBrush.IsValid() && CurrentTool == PaintTool.Brush && tr.Hit )
        {
            float dynamicOffset = HoverOffset;
            if ( tr.GameObject.IsValid() && tr.GameObject.Tags.Has( "pot" ) ) dynamicOffset = HoverOffset + 1.5f;

            Vector3 targetPos = tr.HitPosition + (tr.Normal * dynamicOffset);
            PaintBrush.WorldPosition = Vector3.Lerp( PaintBrush.WorldPosition, targetPos, Time.Delta * 25f );
        }

        if ( CurrentTool == PaintTool.Select ) HandleSelectLogic();
        else if ( tr.Hit ) HandleBrushLogic( tr );
    }

    private void HandleSelectLogic()
    {
        if ( Input.Pressed( "attack1" ) )
        {
            var ray = DeskCamera.ScreenPixelToRay( Mouse.Position );
            var tr  = Scene.Trace.Ray( ray, 5000f ).Run();

            if ( tr.Hit && tr.GameObject.IsValid() )
            {
                var paintable = tr.GameObject.Components.Get<PaintableModel>( FindMode.EverythingInSelfAndAncestors );
                if ( paintable.IsValid() )
                {
                    _currentModel = paintable;
                    _miniDistance = Vector3.DistanceBetween( DeskCamera.GameObject.WorldPosition, tr.HitPosition );
                }
            }
        }

        if ( !_currentModel.IsValid() ) return;

        if ( Input.MouseWheel.y != 0 )
            _miniDistance = Math.Clamp( _miniDistance - (Input.MouseWheel.y * 3f), 10f, 60f );

        if ( Input.Down( "attack2" ) )
        {
            _currentModel.GameObject.WorldRotation *= Rotation.FromYaw( -Mouse.Delta.x * 0.5f );
            _currentModel.GameObject.WorldRotation *= Rotation.FromPitch( -Mouse.Delta.y * 0.5f );
        }
        else if ( Input.Down( "attack1" ) )
        {
            var ray = DeskCamera.ScreenPixelToRay( Mouse.Position );
            _currentModel.GameObject.WorldPosition = Vector3.Lerp( _currentModel.GameObject.WorldPosition, ray.Position + ray.Forward * _miniDistance, Time.Delta * 15f );
        }
    }

    private void HandleBrushLogic( SceneTraceResult tr )
    {
        if ( Input.Pressed( "attack1" ) )
        {
            var pot = tr.GameObject?.Components.Get<PaintPot>( FindMode.EverythingInSelfAndAncestors );
            if ( pot is not null )
            {
                _selectedPot = pot;
                if ( BrushTipRenderer.IsValid() ) BrushTipRenderer.Tint = pot.PaintColor;
                return;
            }
        }

        if ( Input.Down( "attack1" ) && _selectedPot is not null && _currentModel is not null )
        {
            var hitPaintable = tr.GameObject?.Components.Get<PaintableModel>( FindMode.EverythingInSelfAndAncestors );
            if ( hitPaintable == _currentModel )
            {
                _currentModel.PaintAtTriangle( tr.Triangle, tr.HitPosition, _selectedPot.PaintColor, _selectedPot.BrushSize * 100f );
            }
        }
    }

    private void EnterPaintMode()
    {
        IsActive = true;

        if ( PlayerCamera.IsValid() ) PlayerCamera.Enabled = false;
        if ( DeskCamera.IsValid() )   { DeskCamera.Priority = 10; DeskCamera.Enabled = true; }

        _playerController = Scene.GetAllComponents<PlayerController>().FirstOrDefault();
        if ( _playerController.IsValid() ) _playerController.GameObject.Enabled = false;

        if ( PaintBrush.IsValid() ) PaintBrush.Enabled = (CurrentTool == PaintTool.Brush);

        Mouse.Visibility = MouseVisibility.Visible;
    }

    private void ExitPaintMode()
    {
        IsActive = false;
        _currentModel?.SavePainting();
        _currentModel = null;

        if ( DeskCamera.IsValid() )   { DeskCamera.Priority = 0; DeskCamera.Enabled = false; }
        if ( PlayerCamera.IsValid() ) { PlayerCamera.Priority = 1; PlayerCamera.Enabled = true; }

        if ( _playerController.IsValid() ) _playerController.GameObject.Enabled = true;
        if ( PaintBrush.IsValid() ) PaintBrush.Enabled = false;

        Mouse.Visibility = MouseVisibility.Hidden;
    }
}
