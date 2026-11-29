// Persists the selected profile's strategic campaign with the shared atomic JSON store.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal sealed class ConquestStore
{
    private readonly string profileId;
    private readonly string path;
    private readonly IReadOnlyDictionary<string, int> units;

    public ConquestStore(string profileId, IReadOnlyDictionary<string, int> units)
    {
        if (!ProfileStore.ValidId(profileId)) throw new ArgumentException("Select a valid player profile.");
        this.profileId = profileId;
        this.units = units;
        path = ProjectSettings.GlobalizePath($"user://Profiles/{profileId}/conquest.json");
    }

    // =========================================================
    // Create only when neither the save nor its backup exists.
    public ConquestCampaign Open(out bool recovered)
    {
        var campaign = AtomicJsonFile.Load<ConquestCampaign>(path, Valid, () => null, out recovered);
        if (campaign != null) return campaign.Upgrade();
        campaign = ConquestCampaign.Create(profileId);
        Save(campaign);
        return campaign;
    }

    public void Save(ConquestCampaign campaign) => AtomicJsonFile.Save(path, campaign, Valid);

    private bool Valid(ConquestCampaign campaign) => campaign.IsValid(profileId, units);
}
