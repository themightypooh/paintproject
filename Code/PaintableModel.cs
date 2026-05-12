using Sandbox;
using System;
using System.Linq;

public sealed class PaintableModel : Component
{
    public UnitData UnitData { get; set; }
    [Property] public int CanvasResolution { get; set; } = 1024;

    public Texture Canvas { get; private set; }
    private byte[] _pixels;
    private ModelRenderer _renderer;
    private bool _initialized;

    // Cached mesh data for UV lookup
    private Vertex[] _vertices;
    private uint[]   _indices;

    protected override void OnStart()
    {
        _renderer = Components.Get<ModelRenderer>();
        int res = CanvasResolution;
        _pixels = new byte[res * res * 4];

        for ( int i = 0; i < _pixels.Length; i += 4 )
        {
            _pixels[i]     = 255;
            _pixels[i + 1] = 255;
            _pixels[i + 2] = 255;
            _pixels[i + 3] = 255;
        }

        Canvas = Texture.Create( res, res ).WithDynamicUsage().Finish();
        Canvas.Update( _pixels, 0, 0, res, res );
        TryLoadSavedPainting();
    }

    protected override void OnUpdate()
    {
        if ( !_initialized && _renderer.IsValid() && _renderer.Model is not null )
        {
            var baseMat = _renderer.MaterialOverride ?? _renderer.Model.Materials.FirstOrDefault();
            if ( baseMat is not null )
            {
                var mat = baseMat.CreateCopy( "paintable_mat" );
                mat.Set( "g_tColor", Canvas );
                _renderer.MaterialOverride = mat;
                _initialized = true;
            }

            // Cache mesh data once the model is ready
            _vertices = _renderer.Model.GetVertices();
            _indices  = _renderer.Model.GetIndices();
        }
    }

    public void PaintAtTriangle( int triangleIndex, Vector3 worldHitPos, Color paintColor, float radius )
    {
        if ( _pixels is null ) return;

        // Try barycentric UV first if mesh data is available and indices are valid
        if ( _vertices != null && _indices != null )
        {
            int triBase = triangleIndex * 3;
            if ( triBase >= 0 && triBase + 2 < _indices.Length )
            {
                uint i0 = _indices[triBase];
                uint i1 = _indices[triBase + 1];
                uint i2 = _indices[triBase + 2];

                // Make sure vertex indices are also in range
                if ( i0 < _vertices.Length && i1 < _vertices.Length && i2 < _vertices.Length )
                {
                    var v0 = _vertices[i0];
                    var v1 = _vertices[i1];
                    var v2 = _vertices[i2];

                    var localHit = GameObject.WorldTransform.PointToLocal( worldHitPos );

                    var uv = BarycentricUV(
                        localHit,
                        v0.Position, v1.Position, v2.Position,
                        new Vector2( v0.TexCoord0.x, v0.TexCoord0.y ),
                        new Vector2( v1.TexCoord0.x, v1.TexCoord0.y ),
                        new Vector2( v2.TexCoord0.x, v2.TexCoord0.y )
                    );

                    PaintAtUV( uv, paintColor, radius );
                    return;
                }
            }
        }

        // Fallback: project world hit position onto the model's bounding box to get a UV
        PaintAtUVFallback( worldHitPos, paintColor, radius );
    }

    private void PaintAtUVFallback( Vector3 worldHitPos, Color paintColor, float radius )
    {
        var bounds = _renderer.IsValid() ? _renderer.Bounds : new BBox( GameObject.WorldPosition, 10f );
        float u = MathX.LerpInverse( bounds.Mins.x, bounds.Maxs.x, worldHitPos.x );
        float v = MathX.LerpInverse( bounds.Mins.y, bounds.Maxs.y, worldHitPos.y );
        PaintAtUV( new Vector2( u, v ), paintColor, radius );
    }

    private Vector2 BarycentricUV( Vector3 p, Vector3 a, Vector3 b, Vector3 c,
                                    Vector2 uvA, Vector2 uvB, Vector2 uvC )
    {
        var v0 = b - a;
        var v1 = c - a;
        var v2 = p - a;

        float d00 = Vector3.Dot( v0, v0 );
        float d01 = Vector3.Dot( v0, v1 );
        float d11 = Vector3.Dot( v1, v1 );
        float d20 = Vector3.Dot( v2, v0 );
        float d21 = Vector3.Dot( v2, v1 );

        float denom = d00 * d11 - d01 * d01;
        if ( MathF.Abs( denom ) < 0.0001f ) return (uvA + uvB + uvC) / 3f;

        float bv = (d11 * d20 - d01 * d21) / denom;
        float bw = (d00 * d21 - d01 * d20) / denom;
        float bu = 1f - bv - bw;

        return uvA * bu + uvB * bv + uvC * bw;
    }

    private void PaintAtUV( Vector2 uv, Color paintColor, float radius )
    {
        uv.x = uv.x - MathF.Floor( uv.x );
        uv.y = uv.y - MathF.Floor( uv.y );

        int cx = (int)(uv.x * CanvasResolution);
        int cy = (int)(uv.y * CanvasResolution);
        int r  = Math.Max( 1, (int)radius );

        for ( int x = cx - r; x <= cx + r; x++ )
        {
            for ( int y = cy - r; y <= cy + r; y++ )
            {
                int wx = ((x % CanvasResolution) + CanvasResolution) % CanvasResolution;
                int wy = ((y % CanvasResolution) + CanvasResolution) % CanvasResolution;

                if ( (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r )
                {
                    int idx = (wy * CanvasResolution + wx) * 4;
                    _pixels[idx]     = (byte)(paintColor.r * 255);
                    _pixels[idx + 1] = (byte)(paintColor.g * 255);
                    _pixels[idx + 2] = (byte)(paintColor.b * 255);
                    _pixels[idx + 3] = 255;
                }
            }
        }

        Canvas.Update( _pixels, 0, 0, CanvasResolution, CanvasResolution );
    }

    public void SavePainting()
    {
        if ( UnitData is null ) return;
        FileSystem.Data.CreateDirectory( "paintings" );
        FileSystem.Data.WriteAllBytes( $"paintings/{UnitData.ResourceName}.bin", _pixels );
    }

    private void TryLoadSavedPainting()
    {
        if ( UnitData is null ) return;
        var path = $"paintings/{UnitData.ResourceName}.bin";
        if ( !FileSystem.Data.FileExists( path ) ) return;
        _pixels = FileSystem.Data.ReadAllBytes( path ).ToArray();
        Canvas.Update( _pixels, 0, 0, CanvasResolution, CanvasResolution );
    }
}
