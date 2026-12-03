using FitnessApp.Data;
using FitnessApp.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace FitnessApp.Pages;

public class ExerciseMediaModel(
    FitnessDbContext db,
    ExerciseMediaService mediaService) : PageModel
{
    public async Task<IActionResult> OnGetAsync(int exerciseId)
    {
        var exercise = await db.Exercises
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == exerciseId && !item.IsDeleted);

        if (exercise?.MediaRelativePath is null)
        {
            return NotFound();
        }

        var fullPath = mediaService.GetFullPath(exercise.MediaRelativePath);
        if (!System.IO.File.Exists(fullPath))
        {
            return NotFound();
        }

        return PhysicalFile(fullPath, mediaService.GetContentType(exercise.MediaRelativePath));
    }
}
