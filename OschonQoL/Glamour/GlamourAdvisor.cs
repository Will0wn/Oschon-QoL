using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Dalamud.Game.Inventory;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using Lumina.Excel.Sheets;

namespace OschonQoL.Glamour;

/// <summary>What to do with a piece of gear found in the bags. Listed from "do not store" to "store".</summary>
public enum GlamourAdvice
{
    /// <summary>It sits in the Armoire but a job still needs it: take it back out.</summary>
    TakeBack,

    /// <summary>Better than what one of the player's jobs wears in that slot: put it on, do not store it.</summary>
    Wear,

    /// <summary>Part of a saved gear set: a job still uses it.</summary>
    Keep,

    /// <summary>A job without a saved gear set could still be using it: the player has to look.</summary>
    Check,

    /// <summary>The Armoire takes it: free, and it does not use Glamour Dresser space.</summary>
    Armoire,

    /// <summary>Goes in the Glamour Dresser, at one Glamour Prism.</summary>
    Dresser,
}

/// <summary>One piece of gear and the advice for it.</summary>
public sealed record GlamourEntry(string Name, string Where, int ItemLevel, GlamourAdvice Advice, string Why);

/// <summary>
/// Looks at the gear in the inventory and the Armoury Chest and says, for each piece, whether a job still
/// needs it, or whether it can go in the Armoire or in the Glamour Dresser. "Needs it" is judged on every job
/// of the player, from the saved gear sets, not only on the job in use.
/// </summary>
public sealed class GlamourAdvisor
{
    // A job with no saved gear set may still wear gear this many levels below its own.
    private const int UnknownJobLevelSpan = 10;
    private const uint HighQualityOffset = 1_000_000;

    private static readonly GameInventoryType[] Bags =
    [
        GameInventoryType.Inventory1, GameInventoryType.Inventory2, GameInventoryType.Inventory3, GameInventoryType.Inventory4,
    ];

    private static readonly GameInventoryType[] ArmouryChest =
    [
        GameInventoryType.ArmoryMainHand, GameInventoryType.ArmoryOffHand, GameInventoryType.ArmoryHead, GameInventoryType.ArmoryBody,
        GameInventoryType.ArmoryHands, GameInventoryType.ArmoryLegs, GameInventoryType.ArmoryFeets, GameInventoryType.ArmoryEar,
        GameInventoryType.ArmoryNeck, GameInventoryType.ArmoryWrist, GameInventoryType.ArmoryRings,
    ];

    // Order of the slots in the "equipped" container and in a gear set; a ring fits either of the last two.
    private static readonly Func<EquipSlotCategory, sbyte>[] Slots =
    [
        c => c.MainHand, c => c.OffHand, c => c.Head, c => c.Body, c => c.Gloves, c => c.Waist, c => c.Legs, c => c.Feet,
        c => c.Ears, c => c.Neck, c => c.Wrists, c => c.FingerL, c => c.FingerR,
    ];

    private readonly IDataManager data;
    private readonly IGameInventory inventory;
    private readonly IObjectTable objects;
    // Item row to Armoire row, for every item the Armoire accepts.
    private readonly Task<Dictionary<uint, uint>> armoireItems;

    public GlamourAdvisor(IDataManager data, IGameInventory inventory, IObjectTable objects)
    {
        this.data = data;
        this.inventory = inventory;
        this.objects = objects;

        // Reading the Armoire list takes a few hundred milliseconds: do it once, off the game thread.
        this.armoireItems = Task.Run(() =>
        {
            var rows = new Dictionary<uint, uint>();
            foreach (var row in data.GetExcelSheet<Lumina.Excel.Sheets.Cabinet>())
            {
                if (row.Item.RowId != 0)
                    rows.TryAdd(row.Item.RowId, row.RowId);
            }

            return rows;
        });
    }

    /// <summary>
    /// False until the game has loaded what the Armoire holds, which it does when the player opens the Armoire:
    /// before that, pieces stored there cannot be checked.
    /// </summary>
    public bool ArmoireRead { get; private set; }

    /// <summary>Call on the game thread. Empty when the player is not in the world.</summary>
    public List<GlamourEntry> Scan()
    {
        var entries = new List<GlamourEntry>();
        var player = this.objects.LocalPlayer;
        if (player is null || !this.armoireItems.IsCompletedSuccessfully)
            return entries;

        var items = this.data.GetExcelSheet<Item>();
        var jobs = this.ReadJobs(items, player.ClassJob.RowId);
        var setOfItem = new Dictionary<uint, string>();
        foreach (var job in jobs)
        {
            foreach (var (item, set) in job.SetItems)
                setOfItem.TryAdd(item, set);
        }

        foreach (var (containers, where) in new[] { (Bags, "Inventory"), (ArmouryChest, "Armoury Chest") })
        {
            foreach (var container in containers)
            {
                foreach (var slot in this.inventory.GetInventoryItems(container))
                {
                    if (slot.IsEmpty || !items.TryGetRow(slot.BaseItemId, out var item) || item.EquipSlotCategory.RowId == 0)
                        continue;
                    if (item.EquipSlotCategory.ValueNullable is not { } category || category.SoulCrystal > 0)
                        continue;
                    entries.Add(this.Advise(item, category, where, jobs, setOfItem));
                }
            }
        }

        this.AddStoredInArmoire(entries, items, jobs, setOfItem);

        return entries.OrderBy(e => e.Advice).ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private GlamourEntry Advise(Item item, EquipSlotCategory category, string where, List<Job> jobs, Dictionary<uint, string> setOfItem)
    {
        var name = item.Name.ToString();
        var itemLevel = (int)item.LevelItem.RowId;
        GlamourEntry Entry(GlamourAdvice advice, string why) => new(name, where, itemLevel, advice, why);

        if (setOfItem.TryGetValue(item.RowId, out var set))
            return Entry(GlamourAdvice.Keep, $"Part of your gear set \"{set}\".");

        string? unknown = null;
        foreach (var job in jobs)
        {
            if (!job.CanWear(item) || item.LevelEquip > job.Level)
                continue;
            if (job.Worn is { } worn)
            {
                // The weakest piece among the slots this one fits (rings fit two).
                var current = int.MaxValue;
                for (var i = 0; i < Slots.Length; i++)
                {
                    if (Slots[i](category) > 0)
                        current = Math.Min(current, worn[i]);
                }

                if (current != int.MaxValue && itemLevel > current)
                    return Entry(GlamourAdvice.Wear, $"Item level {itemLevel}; your {job.Name} has {current} there: put it on first.");
            }
            else if (job.Level - item.LevelEquip <= UnknownJobLevelSpan)
            {
                unknown ??= $"Your {job.Name} (level {job.Level}) has no saved gear set and could be wearing it: look before storing.";
            }
        }

        if (unknown is not null)
            return Entry(GlamourAdvice.Check, unknown);
        if (this.armoireItems.Result.ContainsKey(item.RowId))
            return Entry(GlamourAdvice.Armoire, "No job of yours needs it. The Armoire takes it for free.");
        return Entry(GlamourAdvice.Dresser, "No job of yours needs it. Glamour Dresser, one Glamour Prism.");
    }

    // Pieces already in the Armoire that a job still needs: the same judgement as for the bags, kept only
    // when it says "do not store". The game is only read here, never asked to move anything.
    private unsafe void AddStoredInArmoire(List<GlamourEntry> entries, Lumina.Excel.ExcelSheet<Item> items, List<Job> jobs, Dictionary<uint, string> setOfItem)
    {
        var state = UIState.Instance();
        this.ArmoireRead = state != null && state->Cabinet.IsCabinetLoaded();
        if (!this.ArmoireRead)
            return;

        foreach (var (itemId, armoireRow) in this.armoireItems.Result)
        {
            if (!state->Cabinet.IsItemInCabinet(armoireRow) || !items.TryGetRow(itemId, out var item))
                continue;
            if (item.EquipSlotCategory.ValueNullable is not { } category || item.EquipSlotCategory.RowId == 0)
                continue;
            var advice = this.Advise(item, category, "Armoire", jobs, setOfItem);
            if (advice.Advice is GlamourAdvice.Wear or GlamourAdvice.Keep)
                entries.Add(advice with { Advice = GlamourAdvice.TakeBack, Why = advice.Why + " Take it back out of the Armoire." });
            else if (advice.Advice == GlamourAdvice.Check)
                entries.Add(advice with { Why = advice.Why.Replace("look before storing", "it is in the Armoire now") });
        }
    }

    // Every job the player has levelled, with what it wears: from its saved gear sets, and for the job in
    // use from what is equipped right now.
    private unsafe List<Job> ReadJobs(Lumina.Excel.ExcelSheet<Item> items, uint currentJob)
    {
        var jobs = new Dictionary<uint, Job>();
        var state = PlayerState.Instance();
        foreach (var row in this.data.GetExcelSheet<ClassJob>())
        {
            var abbreviation = row.Abbreviation.ToString();
            if (state == null || row.ExpArrayIndex < 0 || row.ExpArrayIndex >= state->ClassJobLevels.Length || string.IsNullOrEmpty(abbreviation))
                continue;
            int level = state->ClassJobLevels[row.ExpArrayIndex];
            if (level <= 0)
                continue;
            jobs[row.RowId] = new Job(abbreviation, level, typeof(ClassJobCategory).GetProperty(abbreviation, BindingFlags.Public | BindingFlags.Instance));
        }

        var gearsets = RaptureGearsetModule.Instance();
        if (gearsets != null)
        {
            foreach (ref var entry in gearsets->Entries)
            {
                if (!entry.Flags.HasFlag(RaptureGearsetModule.GearsetFlag.Exists) || !jobs.TryGetValue(entry.ClassJob, out var job))
                    continue;
                var setName = entry.NameString;
                job.Worn ??= new int[Slots.Length];
                for (var i = 0; i < entry.Items.Length && i < Slots.Length; i++)
                {
                    var id = entry.Items[i].ItemId;
                    if (id >= HighQualityOffset)
                        id -= HighQualityOffset;
                    if (id == 0 || !items.TryGetRow(id, out var item))
                        continue;
                    job.SetItems.TryAdd(id, setName);
                    job.Worn[i] = Math.Max(job.Worn[i], (int)item.LevelItem.RowId);
                }
            }
        }

        if (jobs.TryGetValue(currentJob, out var current))
        {
            current.Worn ??= new int[Slots.Length];
            foreach (var slot in this.inventory.GetInventoryItems(GameInventoryType.EquippedItems))
            {
                if (slot.IsEmpty || slot.InventorySlot >= Slots.Length || !items.TryGetRow(slot.BaseItemId, out var item))
                    continue;
                current.Worn[slot.InventorySlot] = Math.Max(current.Worn[slot.InventorySlot], (int)item.LevelItem.RowId);
            }
        }

        return jobs.Values.ToList();
    }

    private sealed class Job(string name, int level, PropertyInfo? wearable)
    {
        public string Name { get; } = name;

        public int Level { get; } = level;

        /// <summary>Item level in each slot, or null when nothing is known about what this job wears.</summary>
        public int[]? Worn { get; set; }

        /// <summary>Items of this job's saved gear sets, with the name of the set.</summary>
        public Dictionary<uint, string> SetItems { get; } = new();

        public bool CanWear(Item item) =>
            wearable is not null && item.ClassJobCategory.ValueNullable is { } category && wearable.GetValue(category) is true;
    }
}
