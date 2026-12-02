using System.ComponentModel.DataAnnotations;
using FitnessApp.Data;
using FitnessApp.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace FitnessApp.Pages;

public class MaterialsModel(FitnessDbContext db) : PageModel
{
    public IReadOnlyList<EquipmentItem> Items { get; private set; } = [];

    public IReadOnlyList<EquipmentType> EquipmentTypes { get; private set; } = [];

    public string? Search { get; private set; }

    public string SortOrder { get; private set; } = "name";

    public bool ShowEditor { get; private set; }

    public bool ShowTypeEditor { get; private set; }

    public bool TypeCreated { get; private set; }

    [BindProperty]
    public MaterialInput Input { get; set; } = new();

    [BindProperty]
    public MaterialTypeInput TypeInput { get; set; } = new();

    public async Task OnGetAsync(string? search, string? sort, bool typeCreated = false)
    {
        TypeCreated = typeCreated;
        await LoadPageAsync(search, sort);
    }

    public async Task<IActionResult> OnPostSaveAsync(string? search, string? sort)
    {
        Search = search;
        SortOrder = NormalizeSort(sort);
        ShowEditor = true;
        ModelState.Remove("Name");
        ModelState.Remove("TypeInput");
        ModelState.Remove("TypeInput.Name");

        if (Input.WeightValue.HasValue != Input.WeightUnit.HasValue)
        {
            ModelState.AddModelError("Input.WeightUnit", "Choose a unit when entering a weight.");
        }

        if (Input.WeightValue is double weightValue && (!double.IsFinite(weightValue) || weightValue < 0))
        {
            ModelState.AddModelError("Input.WeightValue", "Enter a valid, non-negative weight.");
        }

        if (Input.WeightUnit is WeightUnit weightUnit && !Enum.IsDefined(weightUnit))
        {
            ModelState.AddModelError("Input.WeightUnit", "Choose a valid weight unit.");
        }

        var equipmentType = Input.EquipmentTypeId is int equipmentTypeId
            ? await db.EquipmentTypes.FirstOrDefaultAsync(type => type.Id == equipmentTypeId)
            : null;
        if (equipmentType is null)
        {
            ModelState.AddModelError("Input.EquipmentTypeId", "Choose a material type.");
        }

        EquipmentItem? item = null;
        if (Input.Id is int itemId)
        {
            item = await db.EquipmentItems
                .FirstOrDefaultAsync(equipmentItem => equipmentItem.Id == itemId && !equipmentItem.IsDeleted);
            if (item is null)
            {
                return NotFound();
            }
        }

        if (!ModelState.IsValid)
        {
            await LoadPageAsync(Search, SortOrder);
            return Page();
        }

        item ??= new EquipmentItem();
        item.EquipmentTypeId = equipmentType!.Id;
        item.WeightValue = Input.WeightValue;
        item.WeightUnit = Input.WeightUnit;
        item.BandColor = string.IsNullOrWhiteSpace(Input.BandColor) ? null : Input.BandColor.Trim();

        if (Input.Id is null)
        {
            db.EquipmentItems.Add(item);
        }

        await db.SaveChangesAsync();
        return RedirectToPage("/Materials", new { search = Search, sort = SortOrder });
    }

    public async Task<IActionResult> OnPostCreateTypeAsync(string? search, string? sort)
    {
        Search = search;
        SortOrder = NormalizeSort(sort);
        ShowTypeEditor = true;

        var typeName = TypeInput.Name?.Trim() ?? string.Empty;
        if (await db.EquipmentTypes.AnyAsync(type => type.Name == typeName))
        {
            ModelState.AddModelError("TypeInput.Name", "A material type with this name already exists.");
        }

        if (!ModelState.IsValid)
        {
            await LoadPageAsync(Search, SortOrder);
            return Page();
        }

        db.EquipmentTypes.Add(new EquipmentType { Name = typeName });
        await db.SaveChangesAsync();
        return RedirectToPage("/Materials", new { search = Search, sort = SortOrder, typeCreated = true });
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id, string? search, string? sort)
    {
        var item = await db.EquipmentItems
            .FirstOrDefaultAsync(equipmentItem => equipmentItem.Id == id && !equipmentItem.IsDeleted);
        if (item is null)
        {
            return NotFound();
        }

        item.IsDeleted = true;
        await db.SaveChangesAsync();
        return RedirectToPage("/Materials", new { search, sort = NormalizeSort(sort) });
    }

    private async Task LoadPageAsync(string? search, string? sort)
    {
        Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        SortOrder = NormalizeSort(sort);
        EquipmentTypes = await db.EquipmentTypes
            .OrderBy(type => type.Name)
            .ToListAsync();

        IQueryable<EquipmentItem> items = db.EquipmentItems
            .Where(item => !item.IsDeleted)
            .Include(item => item.EquipmentType);
        if (Search is not null)
        {
            items = items.Where(item =>
                EF.Functions.Like(item.EquipmentType.Name, $"%{Search}%") ||
                (item.BandColor != null && EF.Functions.Like(item.BandColor, $"%{Search}%")));
        }

        items = SortOrder == "name_desc"
            ? items.OrderByDescending(item => item.EquipmentType.Name)
                .ThenBy(item => item.WeightValue)
                .ThenBy(item => item.BandColor)
            : items.OrderBy(item => item.EquipmentType.Name)
                .ThenBy(item => item.WeightValue)
                .ThenBy(item => item.BandColor);
        Items = await items.ToListAsync();
    }

    private static string NormalizeSort(string? sort) =>
        string.Equals(sort, "name_desc", StringComparison.OrdinalIgnoreCase) ? "name_desc" : "name";

    public class MaterialInput
    {
        public int? Id { get; set; }

        public int? EquipmentTypeId { get; set; }

        public double? WeightValue { get; set; }

        public WeightUnit? WeightUnit { get; set; }

        [StringLength(50)]
        public string? BandColor { get; set; }
    }

    public class MaterialTypeInput
    {
        [Required]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;
    }
}
