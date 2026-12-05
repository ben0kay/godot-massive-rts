// Optional painted-battle prewarm of the existing short-step clearance certificates.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;

namespace MassiveRts;

public partial class BenchmarkArena
{
    private bool navigationPreparationRequested, navigationPreparationAll, sharedTraversalRequested;
    private NavigationPreparation navigationPreparation;
    private Label navigationPreparationStatus;

    private sealed class NavigationPreparation(int types, bool all, bool shared, SimulationSettings settings)
    {
        // One bounded certificate build per loading frame. Check elapsed budgets
        // between builds; an individual build has the existing fixed work cap.
        private const int MaxBuilds = 4;
        private readonly double workBudgetMs = Math.Clamp(settings.CertificatePreparationWorkMs, 1, 150);
        private const double WallBudgetMs = 150;

        private readonly int[] deployed = new int[types], reserves = new int[types];
        private readonly List<(Profile Key, int Deployed, int Reserve, string Names, bool Selected)> profiles = new();
        private readonly List<ObstacleField> fields = new();
        private readonly Dictionary<ObstacleField, string> results = new();
        private ObstacleField root;
        private long started;
        private double selectionMs, workMs, largestMs, wallMs;
        private ObstacleNavigation originalRouter;
        private PreparedTraversability traversal;
        private string traversalFallback;
        internal bool SharedRequested => shared;
        internal string SharedStatus => !shared ? "shared traversal OFF" :
            traversal == null ? traversalFallback ?? "shared traversal pending" :
            traversal.Outcome == null ? $"shared traversal · {traversal.AllocatedTiles} tiles allocated" :
            $"shared traversal {traversal.Outcome} · {traversal.ReadyProfiles} ready";
        private int next;
        private bool finished;
        internal int Ready { get; private set; }
        internal int Total => fields.Count;
        internal int Processed => next;
        internal string Outcome { get; private set; } = "Awaiting movement fields";

        private readonly record struct Profile(float Tier, float Slope, float Radius, ObstacleField Field);

        internal void Count(IEnumerable<SoldierPlacement> placements, ReserveWave blue, ReserveWave red)
        {
            foreach (var placement in placements) deployed[placement.Type]++;
            if (blue != null)
                foreach (var placement in blue.Soldiers) reserves[placement.Type]++;
            if (red != null)
                foreach (var placement in red.Soldiers) reserves[placement.Type]++;
        }

        internal void Initialize(RuntimeUnitCatalog catalog, ObstacleNavigation router, ObstacleField obstacles,
            bool consumerEnabled)
        {
            started = Stopwatch.GetTimestamp();
            root = obstacles;
            originalRouter = router;
            var demand = new Dictionary<Profile, (int Deployed, int Reserve, string Names)>();
            for (int type = 0; type < deployed.Length; type++)
            {
                if (deployed[type] + reserves[type] == 0) continue;
                ref readonly var unit = ref catalog[type];
                var key = new Profile(unit.SizeTier, unit.MaximumSlopeDegrees, unit.Footprint,
                    router?.PreparedMovementField(type));
                var row = demand.GetValueOrDefault(key);
                demand[key] = (row.Deployed + deployed[type], row.Reserve + reserves[type],
                    row.Names == null ? unit.Name : row.Names + ", " + unit.Name);
            }

            // Restrictive means heavy obstacle permissions and a low slope cap.
            // Give lower slope caps and then larger footprints first access to the budget.
            var scheduled = new HashSet<ObstacleField>();
            foreach (var (key, row) in demand.OrderBy(pair => pair.Key.Slope)
                         .ThenByDescending(pair => pair.Key.Radius).ThenByDescending(pair => pair.Key.Tier))
            {
                bool selected = all || (key.Tier >= 3.5f && key.Slope <= 35f);
                profiles.Add((key, row.Deployed, row.Reserve, row.Names, selected));
                if (selected && key.Field != null && scheduled.Add(key.Field)) fields.Add(key.Field);
            }
            selectionMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            if (!profiles.Any(profile => profile.Selected)) Finish("No participating profiles matched the policy");
            else if (!consumerEnabled) Finish("No enabled clearance consumer");
            else if (fields.Count == 0) Finish("No existing effective movement field");
            else Outcome = "Preparing clearance certificates";
        }

        internal bool Advance(MovementExperiments experiments, ObstacleField obstacles)
        {
            if (finished) return true;
            if (root != obstacles) return Finish("Movement field replaced");
            if (next >= MaxBuilds || workMs >= workBudgetMs ||
                Stopwatch.GetElapsedTime(started).TotalMilliseconds >= WallBudgetMs)
                return Finish("Preparation budget exhausted");

            long slice = Stopwatch.GetTimestamp();
            var field = fields[next++];
            bool ready = experiments.TryPrewarm(root, field);
            if (ready) Ready++;
            results.Add(field, ready ? "prebuilt" : "unsupported field");
            Measure(slice);
            return next == fields.Count && Finish(Ready > 0 ? "Prewarm complete" : "No supported certificate fields");
        }

        private void Measure(long start)
        {
            double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            workMs += ms;
            largestMs = Math.Max(largestMs, ms);
        }

        private bool Finish(string outcome)
        {
            wallMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            Outcome = outcome;
            return finished = true;
        }

        internal bool AdvanceShared(ObstacleNavigation router, ObstacleField obstacles)
        {
            if (!shared) return true;
            if (root != obstacles || originalRouter != router)
            {
                traversalFallback = "Shared traversal discarded: movement field or router replaced";
                traversal = null;
                return true;
            }
            traversal ??= new PreparedTraversability(root, profiles.Where(profile => profile.Selected)
                .Select(profile => new PreparedTraversability.Key(profile.Key.Tier, profile.Key.Slope,
                    profile.Key.Radius, profile.Key.Field)),
                Math.Clamp(settings.SharedTraversalSliceMs, 1, 8),
                Math.Clamp(settings.SharedTraversalElapsedMs, 1, 3000),
                Math.Clamp(settings.SharedTraversalPayloadMiB, 1, 16) * 1024 * 1024);
            if (!traversal.Advance()) return false;
            if (traversal.HasData && router != null) router.PreparedTraversal = traversal;
            return true;
        }

        internal string Describe()
        {
            var report = new System.Text.StringBuilder(
                $"Experimental navigation preparation · requested ON · effective {(Ready > 0 || traversal?.HasData == true ? "prepared" : "fallback")} · {(all ? "all participating" : "restricted profiles")}\n");
            report.AppendLine($"  {Outcome} · distinct selected fields {Total} · attempted {next} · prebuilt {Ready} · unsupported {next - Ready} · skipped {Total - next}");
            report.AppendLine($"  {wallMs:F3} ms stage elapsed · {selectionMs:F3} ms demand selection · {workMs:F3} ms certificate work ({workBudgetMs:F0} ms budget) · {Math.Max(0, wallMs - selectionMs - workMs):F3} ms gaps/overhead · largest certificate slice {largestMs:F3} ms · {Ready * OpenSpaceClearance.PayloadBytes:N0} B certificate array payload");
            report.AppendLine(traversal?.Describe() ?? traversalFallback ?? (shared ? "Shared traversability requested; stage not reached" : "Shared traversability OFF"));
            var fieldIds = new Dictionary<ObstacleField, int>();
            foreach (var (key, deployedCount, reserveCount, names, selected) in profiles)
            {
                int id = 0;
                if (key.Field != null && !fieldIds.TryGetValue(key.Field, out id))
                {
                    id = fieldIds.Count + 1;
                    fieldIds.Add(key.Field, id);
                }
                string result = !selected ? "outside policy" : key.Field == null ? "field unavailable" :
                    results.GetValueOrDefault(key.Field, "not built");
                report.AppendLine($"  {names} · deployed/reserve {deployedCount}/{reserveCount} · tier {key.Tier:0.##} · slope {key.Slope:0.##}° · radius {key.Radius:0.###} · field {(id == 0 ? "unavailable" : $"#{id}")} · {result}");
                if (selected && traversal?.Find(new(key.Tier, key.Slope, key.Radius, key.Field)) is { } layer)
                    report.AppendLine($"    {layer.Describe()}");
            }
            return report.ToString().TrimEnd();
        }
    }

    private void AddNavigationPreparationControls(VBoxContainer simulation)
    {
        navigationPreparationRequested = forestSettings.EnableExperimentalNavigationPreparation;
        navigationPreparationAll = forestSettings.PrepareAllParticipatingNavigationProfiles;
        sharedTraversalRequested = forestSettings.PrepareSharedTraversability;
        var section = BenchmarkPanel.Section(simulation, "Navigation Preparation", false, out _, compact: true);
        var enabled = new CheckButton
        {
            Text = "Enable Experimental Navigation Preparation",
            ButtonPressed = navigationPreparationRequested,
            TooltipText = "Prepare selected navigation profiles on the next Fight. Clearance certificates still require a PROD1 or PROD4 consumer."
        };
        var all = new CheckButton
        {
            Text = "Prepare All Participating Profiles",
            ButtonPressed = navigationPreparationAll,
            TooltipText = "Include all participating ground profiles. The default selects tier 3.5+ with a slope cap of 35° or less."
        };
        navigationPreparationStatus = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        section.AddChild(enabled);
        section.AddChild(all);
        var shared = new CheckButton
        {
            Text = "Prepare Shared Traversability",
            ButtonPressed = sharedTraversalRequested,
            TooltipText = "Build read-only exact node and neighbor evidence on the next Fight. Independent of PROD1 and PROD4."
        };
        section.AddChild(shared);
        shared.Toggled += requested =>
        {
            sharedTraversalRequested = requested;
            RefreshNavigationPreparationStatus();
        };
        section.AddChild(navigationPreparationStatus);
        enabled.Toggled += requested =>
        {
            navigationPreparationRequested = requested;
            RefreshNavigationPreparationStatus();
        };
        all.Toggled += requested => navigationPreparationAll = requested;
        RefreshNavigationPreparationStatus();
    }

    private string lastNavigationPreparationOutcome;
    private void RefreshNavigationPreparationStatus()
    {
        if (navigationPreparationStatus == null) return;
        navigationPreparationStatus.Text = $"Requested {(navigationPreparationRequested ? "ON" : "OFF")} for next Fight · shared traversal {(sharedTraversalRequested ? "ON" : "OFF")}\n" +
            (lastNavigationPreparationOutcome ?? "Effective: OFF until prepared at Fight");
    }
}
