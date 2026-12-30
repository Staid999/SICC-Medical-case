using Path = System.IO.Path;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Modding.Custom;
using Range = SemanticVersioning.Range;

namespace MedicalSICC;

public record ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "com.staid.medicalsicc";
    public string Name { get; init; } = "SICC Meds";
    public string Author { get; init; } = "Staid999";
    public List<string>? Contributors { get; init; }
    public SemanticVersioning.Version Version { get; init; } = new("1.0.2");
    public Range SptVersion { get; init; } = new("~5.0.0");
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, Range>? ModDependencies { get; init; }
    public string? Url { get; init; }
    public string License { get; init; } = "MIT";
    public bool HasPrepatcher { get; init; } = false;
}

[Injectable(TypePriority = OnLoadOrder.TraderRegistration + 1)]
public class MedicalSiccMod(
    CustomItemService customItemService,
    TradersTable tradersTable,
    TemplateTable templateTable,
    ModHelper modHelper,
    ISptLogger<MedicalSiccMod> logger) : IOnLoad
{
    // Asset bundle location
    private const string Bundle = "sicc_medical/item_container_sicc_medical.bundle";

    // Fixed IDs: do not change once you own the case, or your profile will break
    private const string NewItemId = "6a2f1c0e9b7d4e3a8c5f0001";
    private const string GridId = "6a2f1c0e9b7d4e3a8c5f0002";
    private const string OfferId = "6a2f1c0e9b7d4e3a8c5f0003";

    private const string SiccTpl = "5d235bb686f77443f4331278";
    private const string SimpleContainerParent = "5795f317245977243854e041";
    private const string ContainerHandbookParent = "5b5f6fa186f77409407a7eb7";
    // Meds includes medkits, drugs, stimulants and medical items. Supplies are a separate barter category.
    private const string MedsCategory = "543be5664bdc2dd4348b4569";
    private const string MedicalSuppliesCategory = "57864c8c245977548867e7f1";
    private const string Therapist = "54cb57776803fa99248b456e";
    private const string Roubles = "5449016a4bdc2d6f028b456f";

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (templateTable.Items.ContainsKey(NewItemId))
        {
            logger.Error($"SICC Meds: item {NewItemId} already exists. Check for duplicate mods.");
            return Task.CompletedTask;
        }
        if (!templateTable.Items.TryGetValue(SiccTpl, out var original))
        {
            logger.Error($"SICC Meds: original SICC {SiccTpl} not found. Cannot clone the case.");
            return Task.CompletedTask;
        }

        var folder = modHelper.GetAbsolutePathToModFolder(typeof(MedicalSiccMod).Assembly);
        var settings = CaseSettings.Load(folder);
        var prefab = original.Properties?.Prefab;
        if (HasBundle(folder))
            prefab = new Prefab { Path = Bundle, Rcid = "" };
        else
            logger.Warning("SICC Meds: missing bundle or manifest. Using the original SICC appearance.");

        var result = customItemService.CreateItemFromClone(new NewItemFromCloneDetails
        {
            ItemTplToClone = SiccTpl,
            NewId = NewItemId,
            NewItemName = "sicc_meds",
            ParentId = SimpleContainerParent,
            HandbookParentId = ContainerHandbookParent,
            HandbookPriceRoubles = settings.Price,
            FleaPriceRoubles = settings.Price,
            OverrideProperties = new TemplateItemProperties
            {
                BackgroundColor = "red",
                Prefab = prefab,
                CanSellOnRagfair = true,
                CanRequireOnRagfair = true,
                Grids =
                [
                    new Grid
                    {
                        Name = "main",
                        Id = GridId,
                        Parent = NewItemId,
                        Properties = new GridProperties
                        {
                            CellsH = settings.Width,
                            CellsV = settings.Height,
                            Filters =
                            [
                                new GridFilter
                                {
                                    Filter = [MedsCategory, MedicalSuppliesCategory],
                                    ExcludedFilter = []
                                }
                            ]
                        }
                    }
                ]
            },
            Locales = new Dictionary<string, LocaleDetails>
            {
                ["en"] = new()
                {
                    Name = "S I C C medical",
                    ShortName = "S I C C medical",
                    Description = "A SICC pouch set up to carry medicine and medical supplies."
                }
            }
        });

        if (result.Success != true)
        {
            logger.Error("SICC Meds: could not create the item");
            return Task.CompletedTask;
        }

        logger.Info($"SICC Meds: registered {NewItemId}, {settings.Width}x{settings.Height}, {settings.Price} RUB.");
        AllowWhereverSiccIsAllowed();

       var assort = tradersTable.GetValueOrDefault(Therapist)?.Assort;
        if (assort is null)
            logger.Error("SICC Meds: Therapist assortment unavailable. Case registered without a trader offer.");
        else if (!TryAddOffer(assort, settings.Price))
            logger.Error($"SICC Meds: Therapist offer ID {OfferId} already in use. Existing offer preserved.");
        else
            logger.Info("SICC Meds added to Therapist");

            return Task.CompletedTask;
        }

    
    internal static bool TryAddOffer(TraderAssort assort, int price)
    {
        if (assort.Items.Any(item => item.Id == OfferId) || assort.BarterScheme.ContainsKey(OfferId)
            || assort.LoyalLevelItems.ContainsKey(OfferId))
            return false;

        assort.Items.Add(new Item
        {
            Id = OfferId,
            Template = NewItemId,
            ParentId = "hideout",
            SlotId = "hideout",
            Upd = new Upd { UnlimitedCount = true, StackObjectsCount = 999999 }
        });
        assort.BarterScheme[OfferId] =
            [[new BarterScheme { Count = price, Template = Roubles }]];
        assort.LoyalLevelItems[OfferId] = 1;
        return true;
    }

    internal static bool HasBundle(string folder) =>
        File.Exists(Path.Combine(folder, "bundles.json")) &&
        new FileInfo(Path.Combine(folder, "bundles", Bundle)) is { Exists: true, Length: > 0 };


    // Secure containers list the SICC by ID, so the clone has to be added next to it
    private void AllowWhereverSiccIsAllowed()
    {
        foreach (var template in templateTable.Items.Values)
        {
            foreach (var grid in template.Properties?.Grids ?? [])
            {
                foreach (var filter in grid.Properties?.Filters ?? [])
                {
                    if (filter.Filter?.Contains(SiccTpl) == true && !filter.Filter.Contains(NewItemId))
                        filter.Filter.Add(NewItemId);
                    if (filter.ExcludedFilter?.Contains(SiccTpl) == true && !filter.ExcludedFilter.Contains(NewItemId))
                        filter.ExcludedFilter.Add(NewItemId);
                }
            }
        }
    }
}
