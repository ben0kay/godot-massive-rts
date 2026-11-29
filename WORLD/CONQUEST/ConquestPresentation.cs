// Configures strategic presentation without affecting campaign or battlefield generation.
using Godot;

namespace MassiveRts;

public partial class ConquestPresentation : Resource
{
    [Export(PropertyHint.Range, "8,24,1")] public int TerrainResolution { get; set; } = 15;
    [Export(PropertyHint.Range, "0,1,0.05")] public float VegetationDensity { get; set; } = .78f;
    [Export(PropertyHint.Range, "0,0.5,0.01")] public float OverlayOpacity { get; set; } = .21f;
    [Export(PropertyHint.Range, "0.5,4,0.1")] public float BorderWidth { get; set; } = 1.8f;
    [Export(PropertyHint.Range, "40,72,1")] public float Pitch { get; set; } = 55;
    [Export(PropertyHint.Range, "100,480,5")] public float CloseZoom { get; set; } = 220;
    [Export(PropertyHint.Range, "3,20,0.5")] public float CameraResponse { get; set; } = 11;
}
