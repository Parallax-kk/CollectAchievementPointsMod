using Il2CppInterop.Runtime;
using Nivalis;
using Nivalis.Apartment;
using Nivalis.Dialogue;
using Nivalis.Economy;
using Nivalis.GhostSystem;
using Nivalis.GhostSystem.CustomerLoop;
using NivalisModKit;

namespace CollectAchievementPoints;

internal static class AchievementUnlocker
{
    public static void UnlockApartments(Action onCompleted)
    {
        var series = FindSeries<ApartmentAchievementSeries>(out var achievements);
        if (!Singleton<ApartmentManager>.InstanceExist(out var manager))
            throw new InvalidOperationException("ApartmentManager is not available.");

        var apartments = series.apartments
            ?? throw new InvalidOperationException("Apartment entries are not available.");
        var snapshot = new List<Apartment>();
        for (int i = 0; i < apartments.Count; i++)
            snapshot.Add(apartments[i] ?? throw new InvalidOperationException($"Apartment entry {i} is null."));

        foreach (var apartment in snapshot)
        {
            var entry = apartment.TryCast<IAchievementSeriesEntry>()
                ?? throw new InvalidOperationException($"Apartment '{apartment.name}' is not an achievement entry.");
            if (entry.IsEntryCompleted)
                continue;

            var state = manager.GetState(apartment)
                ?? throw new InvalidOperationException($"Apartment state is unavailable: {apartment.name}.");
            if (state.Discovered)
                throw new InvalidOperationException($"Apartment is discovered but its achievement is incomplete: {apartment.name}.");

            CompleteEntry(series, achievements, entry, () => state.Discover());
            onCompleted();
        }
    }

    public static void UnlockVendors(Action onCompleted)
    {
        var series = FindSeries<VendorAchievementSeries>(out var achievements);
        if (!Singleton<EconomyManager>.InstanceExist(out var manager))
            throw new InvalidOperationException("EconomyManager is not available.");

        var entries = series.Entries?.TryCast<Il2CppSystem.Collections.IEnumerable>()
            ?? throw new InvalidOperationException("Vendor entries do not expose a non-generic enumerator.");
        var vendors = new List<Vendor>();
        var enumerator = entries.GetEnumerator();
        while (enumerator.MoveNext())
        {
            var vendor = enumerator.Current?.TryCast<Vendor>()
                ?? throw new InvalidOperationException("A vendor achievement entry is invalid.");
            vendors.Add(vendor);
        }

        foreach (var vendor in vendors)
        {
            var entry = vendor.TryCast<IAchievementSeriesEntry>()
                ?? throw new InvalidOperationException($"Vendor '{vendor.name}' is not an achievement entry.");
            if (entry.IsEntryCompleted)
                continue;

            CompleteEntry(series, achievements, entry, () => manager.RegisterInteraction(vendor));
            onCompleted();
        }
    }

    public static void UnlockGraffiti(Action onCompleted) =>
        UnlockWorldObjects("Graffiti Achievement Series", onCompleted);

    public static void UnlockMenus(Action onCompleted) =>
        UnlockWorldObjects("Menus Achievement Series", onCompleted);

    public static void UnlockPostcards(Action onCompleted) =>
        UnlockWorldObjects("Postcard Achievement Series", onCompleted);

    public static void UnlockVenues(Action onCompleted)
    {
        var series = FindSeries<VisitedVenuesAchievementSeries>(out var achievements);
        var venues = series.venues
            ?? throw new InvalidOperationException("Visited venue entries are not available.");
        var snapshot = new List<Venue>();
        for (int i = 0; i < venues.Count; i++)
            snapshot.Add(venues[i] ?? throw new InvalidOperationException($"Venue entry {i} is null."));

        foreach (var venue in snapshot)
        {
            var entry = venue.TryCast<IAchievementSeriesEntry>()
                ?? throw new InvalidOperationException($"Venue '{venue.name}' is not an achievement entry.");
            if (entry.IsEntryCompleted)
                continue;

            var state = venue.RuntimeData
                ?? throw new InvalidOperationException($"Venue state is unavailable: {venue.name}.");
            if (state.wasVisitedByPlayer)
                throw new InvalidOperationException($"Venue is visited but its achievement is incomplete: {venue.name}.");

            int previousCompleted = series.CompletedEntriesCount;
            int previousPoints = achievements.Points;
            try
            {
                CompleteEntry(series, achievements, entry, () =>
                {
                    state.wasVisitedByPlayer = true;
                    if (!entry.IsEntryCompleted)
                        throw new InvalidOperationException($"Visited state did not complete venue entry: {venue.name}.");
                    series.CompleteEntry(entry);
                });
            }
            catch
            {
                if (series.CompletedEntriesCount == previousCompleted && achievements.Points == previousPoints)
                    state.wasVisitedByPlayer = false;
                throw;
            }
            onCompleted();
        }
    }

    public static void UnlockAll(Action onCompleted)
    {
        var failures = new List<Exception>();
        foreach (var (name, unlock) in new (string, Action<Action>)[]
        {
            ("Apartments", UnlockApartments),
            ("Graffiti", UnlockGraffiti),
            ("Menus", UnlockMenus),
            ("Postcards", UnlockPostcards),
            ("Vendors", UnlockVendors),
            ("Visited venues", UnlockVenues)
        })
        {
            try
            {
                unlock(onCompleted);
            }
            catch (Exception ex)
            {
                failures.Add(new InvalidOperationException($"{name}: {ex.Message}", ex));
            }
        }

        if (failures.Count > 0)
            throw new AggregateException("One or more achievement categories failed.", failures);
    }

    private static void UnlockWorldObjects(string seriesName, Action onCompleted)
    {
        var series = FindWorldObjectSeries(seriesName, out var achievements);
        if (!GhostManager.TryGetInstance(out var manager))
            throw new InvalidOperationException("GhostManager is not available.");

        var objects = series.worldObjects
            ?? throw new InvalidOperationException($"Entries are unavailable for '{seriesName}'.");
        var ghosts = new Il2CppSystem.Collections.Generic.List<WorldObjectGhost>();
        manager.QueryGhosts(ghosts);
        var targets = new List<(ArticyImportedWorldObj Object, WorldObjectGhost Ghost)>();
        for (int i = 0; i < objects.Length; i++)
        {
            var worldObject = objects[i]
                ?? throw new InvalidOperationException($"World object entry {i} is null in '{seriesName}'.");
            if (worldObject.IsEntryCompleted)
                continue;

            WorldObjectGhost? match = null;
            for (int j = 0; j < ghosts.Count; j++)
            {
                var ghost = ghosts[j];
                if (ghost != null && !ghost.WasUsed &&
                    ghost.WorldObjectDefinition != null &&
                    ghost.WorldObjectDefinition.Pointer == worldObject.Pointer)
                {
                    match = ghost;
                    break;
                }
            }
            if (match == null)
                throw new InvalidOperationException($"No unused world object instance was found for '{worldObject.name}'.");
            targets.Add((worldObject, match));
        }

        foreach (var (worldObject, ghost) in targets)
        {
            var entry = worldObject.TryCast<IAchievementSeriesEntry>()
                ?? throw new InvalidOperationException($"World object '{worldObject.name}' is not an achievement entry.");
            if (entry.IsEntryCompleted)
                continue;
            CompleteEntry(series, achievements, entry, () => ghost.Use());
            onCompleted();
        }
    }

    private static MultipleWorldObjectsAchievementSeries FindWorldObjectSeries(
        string name, out AchievementManager manager)
    {
        if (!GameEvents.IsInGame)
            throw new InvalidOperationException("The game is not ready.");
        if (!Singleton<AchievementManager>.InstanceExist(out manager))
            throw new InvalidOperationException("AchievementManager is not available.");
        var seriesList = manager.Series
            ?? throw new InvalidOperationException("Achievement series are not available.");

        MultipleWorldObjectsAchievementSeries? found = null;
        foreach (var series in seriesList)
        {
            if (series == null || !string.Equals(series.name, name, StringComparison.Ordinal))
                continue;
            var candidate = series.TryCast<MultipleWorldObjectsAchievementSeries>()
                ?? throw new InvalidOperationException($"Achievement series '{name}' has an unexpected type.");
            if (found != null)
                throw new InvalidOperationException($"More than one achievement series named '{name}' was found.");
            found = candidate;
        }
        return found ?? throw new InvalidOperationException($"Achievement series '{name}' was not found.");
    }

    private static void CompleteEntry(
        AchievementSeries series, AchievementManager manager, IAchievementSeriesEntry entry, Action update)
    {
        int previousCompleted = series.CompletedEntriesCount;
        int previousPoints = manager.Points;
        int awardedPoints = entry.EntryAwardedPoints;
        update();
        if (!entry.IsEntryCompleted ||
            series.CompletedEntriesCount <= previousCompleted ||
            manager.Points < previousPoints + awardedPoints)
            throw new InvalidOperationException($"Achievement state or points did not update as expected: {entry.StoreAchievementId}.");
    }

    private static T FindSeries<T>(out AchievementManager manager) where T : AchievementSeries
    {
        if (!GameEvents.IsInGame)
            throw new InvalidOperationException("The game is not ready.");
        if (!Singleton<AchievementManager>.InstanceExist(out manager))
            throw new InvalidOperationException("AchievementManager is not available.");
        var seriesList = manager.Series
            ?? throw new InvalidOperationException("Achievement series are not available.");

        T? found = null;
        foreach (var series in seriesList)
        {
            var candidate = series?.TryCast<T>();
            if (candidate == null)
                continue;
            if (found != null)
                throw new InvalidOperationException($"More than one {typeof(T).Name} was found.");
            found = candidate;
        }
        return found ?? throw new InvalidOperationException($"{typeof(T).Name} was not found.");
    }
}
