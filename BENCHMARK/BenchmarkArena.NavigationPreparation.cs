// Optional painted-battle preparation of clearance certificates and optimistic connectivity.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;

namespace MassiveRts;

public partial class BenchmarkArena
{
    private bool navigationPreparationRequested, navigationPreparationAll, terrainConnectivityRequested;
    private NavigationPreparation navigationPreparation;
    private Label navigationPreparationStatus;
    private TerrainConnectivity.Counts retiredConnectivity;
    private int connectivityInvalidations;
    private bool connectivityAttemptRequested, corridorAttemptRequested;
    private ObstacleNavigation.CorridorExperiment.Counts retiredCorridors;

    private sealed class NavigationPreparation(int types, bool all, bool certificates, bool connectivity, bool corridors, SimulationSettings settings)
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
        private int next;
        private ObstacleNavigation preparationRouter;
        private readonly TerrainConnectivity regionMaps = connectivity ? new() : null;
        private (TerrainConnectivity.Profile Profile, string Names)[] regionDemand;
        private TerrainConnectivity.Builder regionBuild;
        private readonly List<string> regionResults = connectivity ? new() : null;
        private int regionIndex, regionPeak;
        private long regionStarted;
        private double regionWorkMs, regionElapsedMs, regionMaxSliceMs;
        private string regionOutcome;
        internal bool WantsConnectivity => connectivity;
        internal string RegionProgress => $"Terrain connectivity · {regionIndex}/{regionDemand?.Length ?? 0} profiles checked";
        internal string RegionStatus => !connectivity ? "" : $" · {regionMaps.Ready} connectivity maps ({regionOutcome})";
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
            preparationRouter = router;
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
            else if (!certificates) Finish("Certificate prewarm disabled");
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

        internal bool AdvanceConnectivity(ObstacleNavigation router, ObstacleField obstacles, bool permanentForest)
        {
            if (!connectivity) return true;
            if (root != obstacles || router != preparationRouter) return FinishRegions("field or router changed");
            if (router == null) return FinishRegions("no movement router");
            long slice = Stopwatch.GetTimestamp();
            if (regionStarted == 0)
            {
                regionStarted = slice;
                regionDemand = profiles.Where(row => row.Selected && row.Key.Field != null)
                    .GroupBy(row => new TerrainConnectivity.Profile(row.Key.Field, row.Key.Radius))
                    .Select(group => (group.Key, string.Join(", ", group.Select(row => row.Names)))).ToArray();
            }
            int cap = Math.Clamp(settings.TerrainConnectivityMemoryMiB, 1, 64) * 1024 * 1024;
            long end = regionStarted + (long)Math.Clamp(settings.TerrainConnectivityElapsedMs, 1, 5000) * Stopwatch.Frequency / 1000;
            long deadline = Math.Min(end, slice + Stopwatch.Frequency * 4 / 1000);
            while (regionIndex < regionDemand.Length && Stopwatch.GetTimestamp() < deadline)
            {
                var (profile, names) = regionDemand[regionIndex];
                int size = TerrainConnectivity.Builder.Size(profile);
                int allocation = TerrainConnectivity.Builder.AllocationBytes(size);
                if (size == 0 || allocation > cap - regionMaps.Payload)
                {
                    regionIndex++;
                    regionResults.Add($"{names} · {(size == 0 ? "unsupported bounds or radius" : "memory budget")}");
                    continue;
                }
                regionBuild ??= new TerrainConnectivity.Builder(profile, size, permanentForest);
                bool done = regionBuild.Advance(deadline, cap - regionMaps.Payload);
                regionPeak = Math.Max(regionPeak, regionMaps.Payload + regionBuild.PeakBytes);
                if (!done && (regionBuild.CompletedMap == null || Stopwatch.GetTimestamp() < end)) break;
                PublishRegion(profile, names, size, done ? "memory budget" : "elapsed budget");
            }
            // The deadline can arrive between slices after the labels are
            // complete. Keep those labels even if the optional index is partial.
            if (regionBuild?.CompletedMap is { } complete && Stopwatch.GetTimestamp() >= end)
            {
                var (profile, names) = regionDemand[regionIndex];
                PublishRegion(profile, names, complete.Size, "elapsed budget");
            }

            double elapsed = Stopwatch.GetElapsedTime(slice).TotalMilliseconds;
            regionWorkMs += elapsed;
            regionMaxSliceMs = Math.Max(regionMaxSliceMs, elapsed);
            if (regionIndex != regionDemand.Length && Stopwatch.GetTimestamp() < end) return false;

            if (regionMaps.Ready > 0) router.Connectivity = regionMaps;
            return FinishRegions(regionIndex < regionDemand.Length ? "elapsed budget exhausted" :
                regionMaps.Ready == 0 ? "no completed profiles" : "finished");
        }

        private void PublishRegion(TerrainConnectivity.Profile profile, string names, int size, string unavailableReason)
        {
            regionMaps.Publish(profile, regionBuild);
            var summary = regionBuild.CompletedMap.Summary;
            string blocks = summary == null ? $"block index unavailable ({unavailableReason})" :
                $"{summary.BlockCount:N0} blocks · {summary.Payload:N0} B block index";
            regionResults.Add($"{names} · {size} × {size} · {regionBuild.Components:N0} components · " +
                $"{regionBuild.Excluded:N0} excluded cells · {regionBuild.Rasterized:N0} rasterized rectangles · {regionBuild.Payload:N0} B · " +
                $"{blocks} · {regionBuild.SummaryMilliseconds:F3} ms block work");
            regionBuild = null;
            regionIndex++;
        }

        private bool FinishRegions(string reason)
        {
            regionBuild = null;
            regionOutcome = reason;
            regionElapsedMs = regionStarted == 0 ? 0 : Stopwatch.GetElapsedTime(regionStarted).TotalMilliseconds;
            return true;
        }

        private const int CorridorMemoryCap = 32 * 1024 * 1024;
        private const int CorridorElapsedMs = 2000;
        private (ObstacleField Field, string Names)[] corridorDemand;
        private readonly List<string> corridorResults = corridors ? new() : null;
        private ObstacleNavigation.CorridorExperiment corridorExperiment;
        private CorridorClearanceField.Builder corridorBuild;
        private int corridorIndex, corridorBytes, corridorPeak;
        private long corridorStart;
        private double corridorWork, corridorLargest, corridorWall;
        private string corridorOutcome;
        internal bool WantsCorridors => corridors;
        internal string CorridorProgress => $"{corridorIndex}/{corridorDemand?.Length ?? 0} movement fields checked";

        internal bool AdvanceCorridors(ObstacleNavigation router, ObstacleField obstacles, MovementExperiments owner)
        {
            if (router == null || router != preparationRouter || root != obstacles || owner?.WantsCorridors != true)
                return FinishCorridors("router or field unavailable");

            long slice = Stopwatch.GetTimestamp();
            if (corridorStart == 0)
            {
                corridorStart = slice;
                // Independent of restricted connectivity and short-step
                // preparation. Prioritize shared fields with the most soldiers.
                corridorDemand = profiles.Where(row => row.Key.Field != null)
                    .GroupBy(row => row.Key.Field)
                    .OrderByDescending(group => group.Sum(row => row.Deployed + row.Reserve))
                    .Select(group => (group.Key, string.Join(", ", group.Select(row => row.Names)))).ToArray();
                corridorExperiment = new ObstacleNavigation.CorridorExperiment(owner);
            }

            long end = corridorStart + CorridorElapsedMs * Stopwatch.Frequency / 1000;
            long deadline = Math.Min(end, slice + 4 * Stopwatch.Frequency / 1000);
            while (corridorIndex < corridorDemand.Length && Stopwatch.GetTimestamp() < deadline)
            {
                var (field, names) = corridorDemand[corridorIndex];
                int size = CorridorClearanceField.Builder.Size(field);
                int peak = CorridorClearanceField.Builder.PeakBytes(size);
                if (size == 0 || peak > CorridorMemoryCap - corridorBytes)
                {
                    corridorResults.Add($"{names} · {(size == 0 ? "unsupported bounds" : "memory budget")}");
                    corridorIndex++;
                    continue;
                }
                corridorBuild ??= new CorridorClearanceField.Builder(field, size);
                corridorPeak = Math.Max(corridorPeak, corridorBytes + peak);
                if (!corridorBuild.Advance(deadline)) break;
                corridorExperiment.Add(field, corridorBuild.Completed);
                corridorBytes += corridorBuild.Payload;
                corridorResults.Add($"{names} · {size} × {size} · pitch 1 · {corridorBuild.Payload:N0} B");
                corridorBuild = null;
                corridorIndex++;
            }
            double elapsed = Stopwatch.GetElapsedTime(slice).TotalMilliseconds;
            corridorWork += elapsed;
            corridorLargest = Math.Max(corridorLargest, elapsed);
            if (corridorIndex < corridorDemand.Length && Stopwatch.GetTimestamp() < end) return false;

            if (corridorExperiment.Ready > 0)
            {
                router.CorridorCertificates = corridorExperiment;
                owner.NotifyCorridorStatus();
            }
            return FinishCorridors(corridorIndex == corridorDemand.Length ? "finished" : "elapsed budget exhausted");
        }

        private bool FinishCorridors(string outcome)
        {
            corridorBuild = null;
            corridorOutcome = outcome;
            corridorWall = corridorStart == 0 ? 0 : Stopwatch.GetElapsedTime(corridorStart).TotalMilliseconds;
            return true;
        }

        private void DescribeCorridors(System.Text.StringBuilder report)
        {
            if (!corridors) return;
            report.AppendLine($"PROD2 · {corridorOutcome ?? "stage incomplete"} · fields ready/selected " +
                $"{corridorExperiment?.Ready ?? 0}/{corridorDemand?.Length ?? 0} · {corridorBytes:N0} B retained · {corridorPeak:N0} B peak array payload");
            report.AppendLine($"  {corridorWork:F3} ms work · {corridorWall:F3} ms elapsed · {corridorLargest:F3} ms largest slice");
            foreach (string result in corridorResults) report.AppendLine("  " + result);
            if (corridorDemand != null)
                for (int i = corridorIndex; i < corridorDemand.Length; i++)
                    report.AppendLine($"  {corridorDemand[i].Names} · incomplete, exact fallback");
        }

        internal string Describe()
        {
            var report = new System.Text.StringBuilder(
                $"Experimental navigation preparation · requested ON · effective {(Ready > 0 ? "prewarmed" : "fallback")} · {(all ? "all participating" : "restricted profiles")}\n");
            report.AppendLine($"  {Outcome} · distinct selected fields {Total} · attempted {next} · prebuilt {Ready} · unsupported {next - Ready} · skipped {Total - next}");
            report.AppendLine($"  {wallMs:F3} ms stage elapsed · {selectionMs:F3} ms demand selection · {workMs:F3} ms certificate work ({workBudgetMs:F0} ms budget) · {Math.Max(0, wallMs - selectionMs - workMs):F3} ms gaps/overhead · largest certificate slice {largestMs:F3} ms · {Ready * OpenSpaceClearance.PayloadBytes:N0} B certificate array payload");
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
            }
            if (!connectivity) report.AppendLine("Terrain connectivity · requested OFF");
            else
            {
                report.AppendLine($"Terrain connectivity · requested ON · {regionOutcome ?? "stage incomplete"} · " +
                    $"{regionMaps.Ready}/{regionDemand?.Length ?? 0} maps ready · {regionMaps.Payload:N0} B retained · {regionPeak:N0} B peak array payload");
                report.AppendLine($"  {regionWorkMs:F3} ms work · {regionElapsedMs:F3} ms elapsed · {regionMaxSliceMs:F3} ms largest slice");
                foreach (var row in regionResults) report.AppendLine("  " + row);
                if (regionDemand != null)
                    for (int i = regionIndex; i < regionDemand.Length; i++)
                        report.AppendLine($"  {regionDemand[i].Names} · unavailable; incomplete");
            }
            DescribeCorridors(report);
            return report.ToString().TrimEnd();
        }
    }

    private void AddNavigationPreparationControls(VBoxContainer simulation)
    {
        navigationPreparationRequested = PresetDebugPreferences?.NavigationPreparation ??
            forestSettings.EnableExperimentalNavigationPreparation;
        navigationPreparationAll = PresetDebugPreferences?.PrepareAll ?? forestSettings.PrepareAllParticipatingNavigationProfiles;
        terrainConnectivityRequested = PresetDebugPreferences?.Connectivity ?? forestSettings.EnableTerrainConnectivity;
        var section = BenchmarkPanel.Section(simulation, "Navigation Preparation", false, out _, compact: true);
        var enabled = new CheckButton
        {
            Text = "Enable Experimental Navigation Preparation",
            ButtonPressed = navigationPreparationRequested,
            TooltipText = "Prewarm existing PROD1/PROD4 certificates on the next Fight when a consumer is enabled."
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
        var connectivity = new CheckButton
        {
            Text = "Enable Terrain Connectivity",
            ButtonPressed = terrainConnectivityRequested,
            TooltipText = "Build selected optimistic movement components on the next Fight. Independent of certificate prewarm."
        };
        section.AddChild(connectivity);
        connectivity.Toggled += requested =>
        {
            terrainConnectivityRequested = requested;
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
        navigationPreparationStatus.Text = $"Requested {(navigationPreparationRequested ? "ON" : "OFF")} for next Fight · terrain connectivity {(terrainConnectivityRequested ? "ON" : "OFF")}\n" +
            (lastNavigationPreparationOutcome ?? "Effective: OFF until prepared at Fight");
    }
}
