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
        private readonly IAiEvaluationService _aiEvaluationService;
        private readonly INotificationService _notificationService;

        public ApplicationService(
            IApplicationRepository applicationRepository,
            IOpportunityRepository opportunityRepository,
            IStudentRepository studentRepository,
            IAiEvaluationService aiEvaluationService,
            INotificationService notificationService)
        {
            _applicationRepository = applicationRepository;
            _opportunityRepository = opportunityRepository;
            _studentRepository = studentRepository;
            _aiEvaluationService = aiEvaluationService;
            _notificationService = notificationService;
        }

        public async Task<bool> ApplyToOpportunityAsync(int studentId, CreateApplicationDto dto, string cvFilePath, string cvText)
        {
            var existing = await _applicationRepository.GetByStudentAndOpportunityAsync(studentId, dto.OpportunityId);
            if (existing is not null)
                return false;

            var opportunity = await _opportunityRepository.GetByIdAsync(dto.OpportunityId);
            if (opportunity is null)
                return false;

            var student = await _studentRepository.GetByIdAsync(studentId);
            if (student is null)
                return false;

            var effectiveCvText = string.IsNullOrWhiteSpace(cvText)
                ? "CV dosyası yüklendi ancak metin çıkarılamadı."
                : cvText;

            var matchResult = await _aiEvaluationService.MatchCvToOpportunityAsync(
                effectiveCvText,
                opportunity.Description,
                opportunity.RequiredSkills);

            var application = new Application
            {
                StudentProfileId = studentId,
                OpportunityId = dto.OpportunityId,
                CvFilePath = cvFilePath,
                MatchPercentage = matchResult.MatchPercentage,
                MatchSummary = matchResult.Summary,
                IsBlindApplication = dto.IsBlindApplication,
                Status = ApplicationStatus.Pending
            };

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