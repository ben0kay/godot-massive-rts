// Routes a catalogue card to the appropriate placement handler.
using System;

namespace MassiveRts;

internal static class UnitPlacementSelection
{
    internal static void Dispatch(AuthoredUnit choice, Action<string> ground, Action<UnitDefinition> air)
    {
        if (choice.Domain == UnitDomain.Air) air(choice.Definition);
        else ground(choice.Id);
    }
}
