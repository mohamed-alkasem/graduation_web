using Graduation_Project.Services.Interfaces;
using GraduationProject.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GraduationProject.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController(ICompanyService companyService) : Controller
    {
        private readonly ICompanyService _companyService = companyService;

        public async Task<IActionResult> PendingCompanies()
        {
            var companies = await _companyService.GetPendingCompaniesAsync();
            return View(companies);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveCompany(int id)
        {
            await _companyService.ApproveCompanyAsync(id);
            return RedirectToAction(nameof(PendingCompanies));
        }
    }
}