using Graduation_Project.Repositories.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

[Authorize(Roles = "Company")]
public class StudentSearchController : Controller
{
    private readonly IStudentRepository _studentRepository;

    public StudentSearchController(IStudentRepository studentRepository)
    {
        _studentRepository = studentRepository;
    }

    public async Task<IActionResult> Index(string? major, int? minScore)
    {
        var query = _studentRepository.GetAllQueryable();

        if (!string.IsNullOrWhiteSpace(major))
            query = query.Where(x => x.Major.Contains(major));

        if (minScore.HasValue)
            query = query.Where(s =>
                s.Projects.Any(p => p.ProjectEvaluation != null && p.ProjectEvaluation.Score >= minScore.Value));

        var result = await query
            .Include(x => x.User)
            .Include(x => x.Projects)
                .ThenInclude(p => p.ProjectEvaluation)
            .ToListAsync();

        return View(result);
    }
}