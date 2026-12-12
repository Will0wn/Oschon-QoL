using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Dalamud.Game.Inventory;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace OschonQoL.Glamour;

/// <summary>What to do with a piece of gear found in the bags.</summary>
public enum GlamourAdvice
{
    /// <summary>Better than what the current job wears in that slot: put it on, do not store it.</summary>
    Wear,

    /// <summary>The Armoire takes it: free, and it does not use Glamour Dresser space.</summary>
    Armoire,

    /// <summary>Goes in the Glamour Dresser, at one Glamour Prism.</summary>
    Dresser,
}

/// <summary>One piece of gear and the advice for it.</summary>
public sealed record GlamourEntry(string Name, string Where, int ItemLevel, GlamourAdvice Advice, string Why);

/// <summary>
/// Looks at the gear in the inventory and the Armoury Chest and says, for each piece, whether to wear it,
/// put it in the Armoire or put it in the Glamour Dresser.
/// </summary>
public sealed class GlamourAdvisor
{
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

    // Order of the slots in the "equipped" container; a ring fits either of the last two.
    private static readonly Func<EquipSlotCategory, sbyte>[] EquippedSlots =
    [
        c => c.MainHand, c => c.OffHand, c => c.Head, c => c.Body, c => c.Gloves, c => c.Waist, c => c.Legs, c => c.Feet,
        c => c.Ears, c => c.Neck, c => c.Wrists, c => c.FingerL, c => c.FingerR,
    ];

    private readonly IDataManager data;
    private readonly IGameInventory inventory;
    private readonly IObjectTable objects;
    private readonly System.Threading.Tasks.Task<HashSet<uint>> armoireItems;

    public GlamourAdvisor(IDataManager data, IGameInventory inventory, IObjectTable objects)
    {
        this.data = data;
        this.inventory = inventory;
        this.objects = objects;

        // Reading the Armoire list takes a few hundred milliseconds: do it once, off the game thread.
        this.armoireItems = System.Threading.Tasks.Task.Run(() =>
            data.GetExcelSheet<Cabinet>().Select(row => row.Item.RowId).Where(id => id != 0).ToHashSet());
    }

    /// <summary>Call on the game thread. Empty when the player is not in the world.</summary>
    public List<GlamourEntry> Scan()
    {
        var entries = new List<GlamourEntry>();
        var player = this.objects.LocalPlayer;
        if (player is null)
            return entries;

        if (!this.armoireItems.IsCompletedSuccessfully)
            return entries;
        var items = this.data.GetExcelSheet<Item>();
        var job = player.ClassJob.ValueNullable?.Abbreviation.ToString() ?? string.Empty;
        var canWear = typeof(ClassJobCategory).GetProperty(job, BindingFlags.Public | BindingFlags.Instance);
        var worn = this.WornItemLevels(items);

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
                    entries.Add(this.Advise(item, category, where, player.Level, canWear, worn));
                }
            }
        }

        return entries.OrderBy(e => e.Advice).ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private GlamourEntry Advise(Item item, EquipSlotCategory category, string where, int level, PropertyInfo? canWear, int[] worn)
    {
        var name = item.Name.ToString();
        var itemLevel = (int)item.LevelItem.RowId;
        var usable = canWear is not null && item.ClassJobCategory.ValueNullable is { } jobs && canWear.GetValue(jobs) is true && item.LevelEquip <= level;
        if (usable)
        {
            // The weakest worn piece among the slots this one fits (rings fit two).
            var current = int.MaxValue;
            for (var i = 0; i < EquippedSlots.Length; i++)
            {
                if (EquippedSlots[i](category) > 0)
                    current = Math.Min(current, worn[i]);
            }

            if (current != int.MaxValue && itemLevel > current)
                return new GlamourEntry(name, where, itemLevel, GlamourAdvice.Wear, $"Item level {itemLevel}, you wear {current} there: put it on first.");
        }

        if (this.armoireItems.Result.Contains(item.RowId))
            return new GlamourEntry(name, where, itemLevel, GlamourAdvice.Armoire, "The Armoire takes it for free.");

        return new GlamourEntry(name, where, itemLevel, GlamourAdvice.Dresser, "Glamour Dresser, one Glamour Prism.");
    }

    // Item level worn in each slot by the current job (0 for an empty slot).
    private int[] WornItemLevels(Lumina.Excel.ExcelSheet<Item> items)
    {
        var levels = new int[EquippedSlots.Length];
        foreach (var slot in this.inventory.GetInventoryItems(GameInventoryType.EquippedItems))
        {
            if (slot.IsEmpty || slot.InventorySlot >= levels.Length || !items.TryGetRow(slot.BaseItemId, out var item))
                continue;
            levels[slot.InventorySlot] = (int)item.LevelItem.RowId;
        }

        return levels;
    }
}
