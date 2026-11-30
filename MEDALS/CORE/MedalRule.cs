// Defines the validation and evaluation contract for authored medal rules.
using Godot;

namespace MassiveRts;

[GlobalClass]
public abstract partial class MedalRule : Resource
{
    internal abstract bool IsValid { get; }
    internal abstract bool IsMet(in BattleMedalStatistics stats);
}
