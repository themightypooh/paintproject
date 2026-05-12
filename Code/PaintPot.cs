using Sandbox;

public sealed class PaintPot : Component
{
    [Property] public Color PaintColor { get; set; } = Color.Red;
    [Property] public float BrushSize { get; set; } = 0.05f;

    [Header( "Visuals" )]
    [Property] public ModelRenderer LiquidRenderer { get; set; }

    protected override void OnStart() => UpdateVisuals();
    protected override void OnValidate() => UpdateVisuals();

    public void UpdateVisuals()
    {
        if ( LiquidRenderer.IsValid() )
        {
            LiquidRenderer.Tint = PaintColor;
        }
    }
}
