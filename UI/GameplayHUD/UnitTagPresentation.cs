// Shared tag labels and category colours for the tactical HUD and Entity Editor.
using Godot;

namespace MassiveRts;

internal static class UnitTagPresentation
{
    internal static readonly (string Name, Color Colour, UnitTags[] Tags)[] Groups =
    {
        ("Unit Class", new Color("8bc7f5"), new[] { UnitTags.Infantry, UnitTags.Vehicle, UnitTags.Tank, UnitTags.Aircraft, UnitTags.Walker }),
        ("Combat Style", new Color("efb77c"), new[] { UnitTags.Melee, UnitTags.Ranged }),
        ("Utility", new Color("9bd7af"), new[] { UnitTags.Fighter, UnitTags.Support, UnitTags.AntiAir })
    };

    internal static string Label(UnitTags tags) => tags.ToString().Replace("AntiAir", "Anti-Air");
}
