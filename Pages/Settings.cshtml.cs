using System.ComponentModel.DataAnnotations;
using FitnessApp.Data;
using FitnessApp.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace FitnessApp.Pages;

public class SettingsModel(FitnessDbContext db) : PageModel
{
    public const string GeneralSection = "general";
    public const string FocusSection = "focus";

    public string Section { get; private set; } = GeneralSection;

    public IReadOnlyList<MuscleGroup> GeneralGroups { get; private set; } = [];

    public IReadOnlyList<FocusMuscleGroup> FocusGroups { get; private set; } = [];

    public IReadOnlyList<MuscleGroup> AvailableGeneralGroups { get; private set; } = [];

    public bool ShowGeneralEditor { get; private set; }

    public bool ShowFocusEditor { get; private set; }

    public bool FocusGroupRestored { get; private set; }

    public GeneralGroupInput GeneralInput { get; set; } = new();

    public FocusGroupInput FocusInput { get; set; } = new();

    public async Task OnGetAsync(string? section = null, bool focusGroupRestored = false)
    {
        Section = NormalizeSection(section);
        FocusGroupRestored = focusGroupRestored;
        await LoadPageAsync();
    }

    public async Task<IActionResult> OnPostSaveGeneralAsync([Bind(Prefix = "GeneralInput")] GeneralGroupInput input)
    {
        Section = GeneralSection;
        ShowGeneralEditor = true;
        GeneralInput = input;
        IgnoreInputValidationErrors(nameof(GeneralInput));

        var name = GeneralInput.Name?.Trim() ?? string.Empty;
        ValidateName(name, "GeneralInput.Name", "A general muscle group");
        if (name.Length > 0 &&
            await db.MuscleGroups.AnyAsync(group =>
                group.Id != GeneralInput.Id && group.Name == name))
        {
            ModelState.AddModelError("GeneralInput.Name", "A general muscle group with this name already exists.");
        }

        MuscleGroup? group = null;
        if (GeneralInput.Id is int id)
        {
            group = await db.MuscleGroups.FindAsync(id);
            if (group is null)
            {
                return NotFound();
            }
        }

        if (!ModelState.IsValid)
        {
            await LoadPageAsync();
            return Page();
        }

        group ??= new MuscleGroup { Name = name };
        group.Name = name;
        if (GeneralInput.Id is null)
        {
            db.MuscleGroups.Add(group);
        }

        await db.SaveChangesAsync();
        return RedirectToPage("/Settings", new { section = GeneralSection });
    }

    public async Task<IActionResult> OnPostDeleteGeneralAsync(int id)
    {
        Section = GeneralSection;
        IgnoreInputValidationErrors();

        var group = await db.MuscleGroups
            .Include(muscleGroup => muscleGroup.FocusGroups)
            .SingleOrDefaultAsync(muscleGroup => muscleGroup.Id == id);
        if (group is null)
        {
            return NotFound();
        }

        if (group.FocusGroups.Count > 0)
        {
            ModelState.AddModelError(
                string.Empty,
                "This group cannot be deleted while focus groups remain associated with it. Removed focus groups are retained for exercise history.");
            await LoadPageAsync();
            return Page();
        }

        db.MuscleGroups.Remove(group);
        await db.SaveChangesAsync();
        return RedirectToPage("/Settings", new { section = GeneralSection });
    }

    public async Task<IActionResult> OnPostSaveFocusAsync([Bind(Prefix = "FocusInput")] FocusGroupInput input)
    {
        Section = FocusSection;
        ShowFocusEditor = true;
        FocusInput = input;
        IgnoreInputValidationErrors(nameof(FocusInput));

        var name = FocusInput.Name?.Trim() ?? string.Empty;
        ValidateName(name, "FocusInput.Name", "A focus group");
        var existingGroup = name.Length == 0
            ? null
            : await db.FocusMuscleGroups
                .FirstOrDefaultAsync(group => group.Name == name && group.Id != FocusInput.Id);
        if (existingGroup is not null && (!existingGroup.IsDeleted || FocusInput.Id.HasValue))
        {
            ModelState.AddModelError("FocusInput.Name", "A focus group with this name already exists.");
        }

        if (FocusInput.MuscleGroupId is not int muscleGroupId ||
            !await db.MuscleGroups.AnyAsync(group => group.Id == muscleGroupId))
        {
            ModelState.AddModelError("FocusInput.MuscleGroupId", "Choose a general muscle group.");
        }

        FocusMuscleGroup? groupToSave = null;
        if (FocusInput.Id is int id)
        {
            groupToSave = await db.FocusMuscleGroups
                .FirstOrDefaultAsync(group => group.Id == id && !group.IsDeleted);
            if (groupToSave is null)
            {
                return NotFound();
            }
        }

        if (!ModelState.IsValid)
        {
            await LoadPageAsync();
            return Page();
        }

        if (FocusInput.Id is null && existingGroup is not null)
        {
            existingGroup.IsDeleted = false;
            await db.SaveChangesAsync();
            return RedirectToPage("/Settings", new { section = FocusSection, focusGroupRestored = true });
        }

        groupToSave ??= new FocusMuscleGroup { Name = name };
        groupToSave.Name = name;
        groupToSave.MuscleGroupId = FocusInput.MuscleGroupId!.Value;
        if (FocusInput.Id is null)
        {
            db.FocusMuscleGroups.Add(groupToSave);
        }

        await db.SaveChangesAsync();
        return RedirectToPage("/Settings", new { section = FocusSection });
    }

    public async Task<IActionResult> OnPostDeleteFocusAsync(int id)
    {
        Section = FocusSection;
        IgnoreInputValidationErrors();

        var group = await db.FocusMuscleGroups
            .FirstOrDefaultAsync(focusGroup => focusGroup.Id == id && !focusGroup.IsDeleted);
        if (group is null)
        {
            return NotFound();
        }

        group.IsDeleted = true;
        await db.SaveChangesAsync();
        return RedirectToPage("/Settings", new { section = FocusSection });
    }

    private async Task LoadPageAsync()
    {
        GeneralGroups = await db.MuscleGroups
            .Include(group => group.FocusGroups)
            .OrderBy(group => group.Name)
            .ToListAsync();
        AvailableGeneralGroups = GeneralGroups;
        FocusGroups = await db.FocusMuscleGroups
            .Where(group => !group.IsDeleted)
            .Include(group => group.MuscleGroup)
            .OrderBy(group => group.MuscleGroup.Name)
            .ThenBy(group => group.Name)
            .ToListAsync();
    }

    private void IgnoreInputValidationErrors(string? inputToKeep = null)
    {
        if (inputToKeep != nameof(GeneralInput))
        {
            RemoveInputValidationErrors(nameof(GeneralInput));
        }

        if (inputToKeep != nameof(FocusInput))
        {
            RemoveInputValidationErrors(nameof(FocusInput));
        }
    }

    private void RemoveInputValidationErrors(string inputName)
    {
        var keysToRemove = ModelState.Keys
            .Where(key =>
                string.Equals(key, inputName, StringComparison.OrdinalIgnoreCase) ||
                key.StartsWith($"{inputName}.", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        foreach (var key in keysToRemove)
        {
            ModelState.Remove(key);
        }
    }

    private void ValidateName(string name, string key, string entityName)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            ModelState.AddModelError(key, $"{entityName} name is required.");
        }
        else if (name.Length > 100)
        {
            ModelState.AddModelError(key, $"{entityName} name cannot exceed 100 characters.");
        }
    }

    private static string NormalizeSection(string? section) =>
        string.Equals(section, FocusSection, StringComparison.OrdinalIgnoreCase)
            ? FocusSection
            : GeneralSection;

    public class GeneralGroupInput
    {
        public int? Id { get; set; }

        [Required]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;
    }

    public class FocusGroupInput
    {
        public int? Id { get; set; }

        [Required]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required]
        public int? MuscleGroupId { get; set; }
    }
}
