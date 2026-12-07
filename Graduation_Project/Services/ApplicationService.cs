using GraduationProject.DTOs.Application;
using Graduation_Project.DTOs.Company;
using GraduationProject.Models;
using Graduation_Project.Repositories.Interfaces;
using Graduation_Project.Services.Interfaces;
using GraduationProject.Repositories.Interfaces;
using GraduationProject.Services.Interfaces;

namespace Graduation_Project.Services
{
    public class ApplicationService : IApplicationService
    {
        private readonly IApplicationRepository _applicationRepository;
        private readonly IOpportunityRepository _opportunityRepository;
        private readonly IStudentRepository _studentRepository;
        private readonly IMatchScoreCalculator _matchScoreCalculator;
        private readonly INotificationService _notificationService;
        private readonly ILogger<ApplicationService> _logger;

        public ApplicationService(
            IApplicationRepository applicationRepository,
            IOpportunityRepository opportunityRepository,
            IStudentRepository studentRepository,
            IMatchScoreCalculator matchScoreCalculator,
            INotificationService notificationService,
            ILogger<ApplicationService> logger)
        {
            _applicationRepository = applicationRepository;
            _opportunityRepository = opportunityRepository;
            _studentRepository = studentRepository;
            _matchScoreCalculator = matchScoreCalculator;
            _notificationService = notificationService;
            _logger = logger;
        }

        public async Task<bool> ApplyToOpportunityAsync(int studentId, CreateApplicationDto dto, string cvFilePath)
        {
            var existing = await _applicationRepository.GetByStudentAndOpportunityAsync(studentId, dto.OpportunityId);
            if (existing is not null)
                return false;

            var opportunity = await _opportunityRepository.GetByIdAsync(dto.OpportunityId);
            if (opportunity is null)
                return false;

            // The full profile is needed so the calculator can see projects and skills.
            var student = await _studentRepository.GetFullStudentProfileByIdAsync(studentId);
            if (student is null)
                return false;

            var application = new Application
            {
                StudentProfileId = studentId,
                OpportunityId = dto.OpportunityId,
                CvFilePath = cvFilePath,
                IsBlindApplication = dto.IsBlindApplication,
                Status = ApplicationStatus.Pending
            };

            // Scoring happens after the blind flag is set on the application, not before.
            // (Previously the model call happened first, so the flag could never affect it.)
            // Identity is excluded from the model payload regardless of the flag - see
            // CandidatePayloadBuilder - so this ordering is defence in depth, not the
            // primary protection.
            var breakdown = await _matchScoreCalculator.CalculateAsync(student, opportunity);

            // The first application to a version of the posting stores its extracted tags
            // on the posting, so later applicants are scored against the same tags.
            if (breakdown.PostingTagsRefreshed)
                _opportunityRepository.Update(opportunity);

            application.MatchStatus = breakdown.Status;

            if (breakdown.IsSuccess)
            {
                application.MatchPercentage = breakdown.WeightedTotal;
                application.TechnicalSkillFitScore =
                    breakdown[MatchScoreCalculator.TechnicalSkillFitComponent]?.Score;
                application.ProjectQualityScore =
                    breakdown[MatchScoreCalculator.ProjectQualityComponent]?.Score;
                application.DomainRelevanceScore =
                    breakdown[MatchScoreCalculator.DomainRelevanceComponent]?.Score;
                application.MatchSummary = breakdown.Summary;
                application.UnmeasurableComponents = breakdown.UnmeasurableComponents.Count > 0
                    ? string.Join(",", breakdown.UnmeasurableComponents)
                    : null;
            }
            else
            {
                // Leave every score null. A failed calculation is not a score of zero,
                // and the application itself must still be recorded.
                _logger.LogWarning(
                    "Application for student {StudentId} to opportunity {OpportunityId} was " +
                    "saved without a match score: {Status} ({Reason}).",
                    studentId, dto.OpportunityId, breakdown.Status, breakdown.FailureReason);

                application.MatchSummary = null;
            }

            await _applicationRepository.AddAsync(application);
            await _applicationRepository.SaveChangesAsync();

            await _notificationService.CreateAsync(
                student.UserId,
                "İsteğiniz gönderildi.",
                "Başvurunuz belirtilen pozisyon için başarıyla gönderilmiştir.",
                NotificationType.ApplicationUpdate);

            return true;
        }

        public async Task<IEnumerable<Application>> GetApplicationsForOpportunityAsync(int opportunityId)
        {
            return await _applicationRepository.GetApplicationsForOpportunityAsync(opportunityId);
        }

        public async Task<IEnumerable<Application>> FilterApplicantsAsync(int opportunityId, ApplicantFilterDto filter)
        {
            return await _applicationRepository.FilterApplicantsAsync(opportunityId, filter);
        }

        public async Task UpdateApplicationStatusAsync(int applicationId, ApplicationStatus status)
        {
            var application = await _applicationRepository.GetByIdAsync(applicationId);
            if (application is null) return;

            application.Status = status;
            application.UpdatedAt = DateTime.UtcNow;

            _applicationRepository.Update(application);
            await _applicationRepository.SaveChangesAsync();

            var applicationWithData = (await _applicationRepository
                .GetApplicationsForOpportunityAsync(application.OpportunityId))
                .FirstOrDefault(a => a.Id == applicationId);

            if (applicationWithData is not null)
            {
                var statusTr = status switch
                {
                    ApplicationStatus.Pending => "Beklemede",
                    ApplicationStatus.UnderReview => "İncelemede",
                    ApplicationStatus.Shortlisted => "Ön Elemeyi Geçti",
                    ApplicationStatus.InterviewScheduled => "Mülakat Planlandı",
                    ApplicationStatus.Accepted => "Kabul Edildi",
                    ApplicationStatus.Rejected => "Reddedildi",
                    _ => status.ToString()
                };

                await _notificationService.CreateAsync(
                    applicationWithData.StudentProfile.UserId,
                    "Başvuru Durumu Güncellendi",
                    $"Başvurunuzun durumu güncellendi: {statusTr}",
                    NotificationType.ApplicationUpdate);
            }
        }
        public async Task<Application?> GetByIdAsync(int applicationId)
        {
            return await _applicationRepository.GetByIdAsync(applicationId);
        }

        public async Task<Application?> GetByIdWithDetailsAsync(int applicationId)
{
    return await _applicationRepository.GetByIdWithDetailsAsync(applicationId);
}

public async Task<int?> GetConversationApplicationIdAsync(int studentId, string companyUserId)
{
    var application = await _applicationRepository
        .GetLatestApplicationForCompanyAndStudentAsync(studentId, companyUserId);

    if (application is null)
        return null;

    return application.Id;
}


public async Task<bool> HasBlindStageApplicationAsync(int studentId, string companyUserId)
{
    if (string.IsNullOrWhiteSpace(companyUserId))
        return false;

    return await _applicationRepository.HasBlindStageApplicationAsync(studentId, companyUserId);
}

public async Task RevealIdentityAsync(int applicationId, string studentUserId)
{
    var application = await _applicationRepository.GetByIdWithDetailsAsync(applicationId);
    if (application is null)
        return;

    if (!application.IsBlindApplication || application.IsIdentityRevealed)
        return;

    if (application.StudentProfile.UserId != studentUserId)
        return;

    application.IsIdentityRevealed = true;
    application.UpdatedAt = DateTime.UtcNow;

    _applicationRepository.Update(application);
    await _applicationRepository.SaveChangesAsync();

    await _notificationService.CreateAsync(
        application.Opportunity.CompanyProfile.UserId,
        "Aday Bilgileri Açıldı",
        "Anonim aday kimlik bilgilerini görüntülemeye açtı.",
        NotificationType.General);
}
    }
}