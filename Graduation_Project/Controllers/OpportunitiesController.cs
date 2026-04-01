using Graduation_Project.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace GraduationProject.Controllers
{
    public class OpportunitiesController : Controller
    {
        private readonly IOpportunityService _opportunityService;
        private readonly ILogger<OpportunitiesController> _logger;

        public OpportunitiesController(
            IOpportunityService opportunityService,
            ILogger<OpportunitiesController> logger)
        {
            _opportunityService = opportunityService;
            _logger = logger;
        }

        public async Task<IActionResult> Index()
        {
            var opportunities = await _opportunityService.GetActiveOpportunitiesAsync();

            _logger.LogWarning("Opportunities Count: {Count}", opportunities.Count());

            return View(opportunities);
        }

        public async Task<IActionResult> Details(int id)
        {
            var opportunities = await _opportunityService.GetActiveOpportunitiesAsync();
            var opportunity = opportunities.FirstOrDefault(x => x.Id == id);

            if (opportunity is null)
                return NotFound();

            return View(opportunity);
        }
    }
}