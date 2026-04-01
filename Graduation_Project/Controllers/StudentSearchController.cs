using Graduation_Project.DTOs.Student;
using Graduation_Project.Repositories.Interfaces;
using GraduationProject.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

[Authorize(Roles = "Company")]
public class StudentSearchController : Controller
{
    private readonly IStudentRepository _studentRepository;
    private readonly INotificationService _notificationService;

    public StudentSearchController(
        IStudentRepository studentRepository,
        INotificationService notificationService)
    {
        _studentRepository = studentRepository;
        _notificationService = notificationService;
    }

    public async Task<IActionResult> Index(StudentSearchFilterDto filter)
    {
        var query = _studentRepository.GetAllQueryable();

        query = query
            .Include(x => x.User)
            .Include(x => x.StudentSkills)
                .ThenInclude(ss => ss.Skill)
            .Include(x => x.Projects)
                .ThenInclude(p => p.ProjectEvaluation);

        if (!string.IsNullOrWhiteSpace(filter.Name))
            query = query.Where(x => x.User != null && x.User.FullName.Contains(filter.Name));

        if (!string.IsNullOrWhiteSpace(filter.University))
            query = query.Where(x => x.University.Contains(filter.University));

        if (!string.IsNullOrWhiteSpace(filter.Faculty))
            query = query.Where(x => x.Faculty.Contains(filter.Faculty));

        if (!string.IsNullOrWhiteSpace(filter.Major))
            query = query.Where(x => x.Major.Contains(filter.Major));

        if (filter.AcademicYear.HasValue)
            query = query.Where(x => x.AcademicYear == filter.AcademicYear.Value);

        if (!string.IsNullOrWhiteSpace(filter.Skill))
            query = query.Where(x =>
                x.StudentSkills.Any(ss => ss.Skill.Name.Contains(filter.Skill)));

        if (!string.IsNullOrWhiteSpace(filter.ProjectTitle))
            query = query.Where(x =>
                x.Projects.Any(p => p.Title.Contains(filter.ProjectTitle)));

        if (filter.HasProjects.HasValue)
        {
            if (filter.HasProjects.Value)
                query = query.Where(x => x.Projects.Any());
            else
                query = query.Where(x => !x.Projects.Any());
        }

        if (filter.MinScore.HasValue)
            query = query.Where(x =>
                x.Projects.Any(p =>
                    p.ProjectEvaluation != null &&
                    p.ProjectEvaluation.Score >= filter.MinScore.Value));

        var result = await query.ToListAsync();
        return View(result);
    }

    public async Task<IActionResult> Profile(int id)
    {
        var student = await _studentRepository.GetFullStudentProfileByIdAsync(id);
        if (student is null)
            return NotFound();

        return View(student);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendNotification(int studentId)
    {
        var student = await _studentRepository.GetByIdAsync(studentId);
        if (student is null)
            return NotFound();

        await _notificationService.CreateAsync(
            student.UserId,
            "Şirketten Mesaj",
            "Sizinle iletişime geçmek istiyoruz. Lütfen hesabınızdaki bildirimleri kontrol edin.",
            GraduationProject.Models.NotificationType.General);

        TempData["SuccessMessage"] = "Bildirim başarıyla gönderildi.";
        return RedirectToAction(nameof(Index));
    }
}