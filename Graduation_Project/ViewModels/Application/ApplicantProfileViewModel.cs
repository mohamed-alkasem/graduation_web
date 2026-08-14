using GraduationProject.DTOs.Screening;

namespace Graduation_Project.ViewModels.Applications
{
    /// <summary>
    /// View model for the applicant profile screen.
    ///
    /// Candidate data is carried exclusively by <see cref="CandidateScreeningDto"/>,
    /// which can only be produced by CandidateScreeningProjection with masking already
    /// applied. This view model deliberately holds no candidate fields of its own, so
    /// there is no way to render an unmasked value from here.
    /// </summary>
    public class ApplicantProfileViewModel
    {
        public CandidateScreeningDto Candidate { get; set; } = null!;

        public int OpportunityId { get; set; }

        /// <summary>Configured weights, so the view can show how the total was formed.</summary>
        public decimal TechnicalSkillFitWeight { get; set; }
        public decimal ProjectQualityWeight { get; set; }
        public decimal DomainRelevanceWeight { get; set; }
    }
}
