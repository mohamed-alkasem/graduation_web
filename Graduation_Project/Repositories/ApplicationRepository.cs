using GraduationProject.Data;
using Graduation_Project.DTOs.Company;
using GraduationProject.Repositories;
using GraduationProject.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
using GraduationProject.Models;

namespace Graduation_Project.Repositories
{
    public class ApplicationRepository : Repository<Application>, IApplicationRepository
    {
        public ApplicationRepository(ApplicationDbContext context) : base(context)
        {
        }

        public async Task<Application?> GetByStudentAndOpportunityAsync(int studentId, int opportunityId)
        {
            return await _context.Applications
                .FirstOrDefaultAsync(a => a.StudentProfileId == studentId && a.OpportunityId == opportunityId);
        }

        public async Task<IEnumerable<Application>> GetApplicationsForOpportunityAsync(int opportunityId)
        {
            return await _context.Applications
                .Where(a => a.OpportunityId == opportunityId)
                .Include(a => a.StudentProfile)
                    .ThenInclude(s => s.User)
                .Include(a => a.StudentProfile)
                    .ThenInclude(s => s.Projects)
                        .ThenInclude(p => p.ProjectEvaluation)
                .Include(a => a.Opportunity)
                    .ThenInclude(o => o.CompanyProfile)
                        .ThenInclude(c => c.User)
                .ToListAsync();
        }

        public async Task<IEnumerable<Application>> FilterApplicantsAsync(int opportunityId, ApplicantFilterDto filter)
        {
            var query = _context.Applications
                .Where(a => a.OpportunityId == opportunityId)
                .Include(a => a.StudentProfile)
                    .ThenInclude(s => s.User)
                .Include(a => a.StudentProfile)
                    .ThenInclude(s => s.Projects)
                        .ThenInclude(p => p.ProjectEvaluation)
                .AsQueryable();

            if (filter.MinMatch.HasValue)
                query = query.Where(a => a.MatchPercentage >= filter.MinMatch.Value);

            if (filter.IsBlind.HasValue)
                query = query.Where(a => a.IsBlindApplication == filter.IsBlind.Value);

            if (!string.IsNullOrWhiteSpace(filter.Major))
                query = query.Where(a => a.StudentProfile.Major.Contains(filter.Major));

            if (filter.MinScore.HasValue)
            {
                query = query.Where(a =>
                    a.StudentProfile.Projects.Any(p =>
                        p.ProjectEvaluation != null &&
                        p.ProjectEvaluation.Score >= filter.MinScore.Value));
            }

            if (filter.MaxScore.HasValue)
            {
                query = query.Where(a =>
                    a.StudentProfile.Projects.Any(p =>
                        p.ProjectEvaluation != null &&
                        p.ProjectEvaluation.Score <= filter.MaxScore.Value));
            }

            return await query.ToListAsync();
        }

        public async Task<Application?> GetByIdWithDetailsAsync(int applicationId)
        {
            // Projects, their evaluations and the skill tags are included because the
            // applicant-profile surfaces screen on exactly those. Without them the
            // profile endpoint returned an empty skills array and no projects, so the
            // company saw a candidate with no evidence at all.
            return await _context.Applications
                .Include(a => a.StudentProfile)
                    .ThenInclude(s => s.User)
                .Include(a => a.StudentProfile)
                    .ThenInclude(s => s.Projects)
                        .ThenInclude(p => p.ProjectEvaluation)
                .Include(a => a.StudentProfile)
                    .ThenInclude(s => s.StudentSkills)
                        .ThenInclude(ss => ss.Skill)
                .Include(a => a.Opportunity)
                    .ThenInclude(o => o.CompanyProfile)
                        .ThenInclude(c => c.User)
                .FirstOrDefaultAsync(a => a.Id == applicationId);
        }

        public async Task<Application?> GetLatestApplicationForCompanyAndStudentAsync(int studentId, string companyUserId)
        {
            return await _context.Applications
                .Include(a => a.StudentProfile)
                    .ThenInclude(s => s.User)
                .Include(a => a.Opportunity)
                    .ThenInclude(o => o.CompanyProfile)
                        .ThenInclude(c => c.User)
                .Where(a =>
                    a.StudentProfileId == studentId &&
                    a.Opportunity.CompanyProfile.UserId == companyUserId)
                .OrderByDescending(a => a.CreatedAt)
                .FirstOrDefaultAsync();
        }

        public async Task<bool> HasBlindStageApplicationAsync(int studentId, string companyUserId)
        {
            return await _context.Applications
                .AnyAsync(a =>
                    a.StudentProfileId == studentId &&
                    a.Opportunity.CompanyProfile.UserId == companyUserId &&
                    a.IsBlindApplication &&
                    !a.IsIdentityRevealed);
        }
    }
}