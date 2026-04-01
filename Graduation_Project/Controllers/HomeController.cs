using System.Diagnostics;
using Graduation_Project.Models;
using GraduationProject.ViewModels.Home;
using Microsoft.AspNetCore.Mvc;

namespace Graduation_Project.Controllers
{
    public class HomeController : Controller
    {
        public IActionResult Index()
        {
            var vm = new HomePageViewModel
            {
                PlatformTitle = "AI Recruitment and Student Evaluation Platform",
                HeroTitle = "A Smart Employment Platform for Students and Companies",
                HeroDescription = "Upload projects, evaluate them with AI, match student CVs with real opportunities, and support fair hiring through blind applications."
            };

            return View(vm);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel
            {
                RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
            });
        }
    }
}