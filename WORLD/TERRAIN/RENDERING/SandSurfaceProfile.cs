// Binds authored sand parameters to the existing scene-local ground material.
using Godot;

namespace MassiveRts;

internal sealed record SandSurfaceProfile(Color Base, Color Secondary, Color Preview,
    float TextureScale, float GrainStrength, float RippleStrength, float RippleScale,
    float ColorVariation, float Relief, float AntiTiling, float PebbleDensity = 0f,
    string TexturePath = SandSurfaceProfile.DefaultTexture)
{
    internal const string DefaultTexture = "res://WORLD/TERRAIN/RENDERING/SandSurfaceTile.png";

    // =========================================================
    internal void Apply(ShaderMaterial material, string prefix)
    {
        material.SetShaderParameter(prefix + "_tile", GD.Load<Texture2D>(TexturePath));
        material.SetShaderParameter(prefix + "_base", Base);
        material.SetShaderParameter(prefix + "_secondary", Secondary);
        material.SetShaderParameter(prefix + "_detail", new Vector4(TextureScale, GrainStrength, RippleScale, RippleStrength));
        material.SetShaderParameter(prefix + "_finish", new Vector4(ColorVariation, Relief, AntiTiling, PebbleDensity));
    }
}
