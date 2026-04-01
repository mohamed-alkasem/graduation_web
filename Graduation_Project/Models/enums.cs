namespace GraduationProject.Models
{
    public enum UserRole
    {
        Admin = 1,
        Student = 2,
        Company = 3
    }

    public enum ProjectEvaluationStatus
    {
        Pending = 1,
        InProgress = 2,
        Evaluated = 3,
        Failed = 4
    }

    public enum OpportunityType
    {
        Job = 1,
        InternshipShort = 2,
        InternshipLong = 3
    }

    public enum ApplicationStatus
    {
        Pending = 1,
        UnderReview = 2,
        Shortlisted = 3,
        InterviewScheduled = 4,
        Accepted = 5,
        Rejected = 6
    }

    public enum NotificationType
    {
        General = 1,
        ApplicationUpdate = 2,
        Interview = 3,
        Opportunity = 4
    }
}