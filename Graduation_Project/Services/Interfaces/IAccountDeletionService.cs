namespace Graduation_Project.Services.Interfaces
{
    /// <summary>
    /// Withdrawal: removal of a student's account and everything derived from it.
    ///
    /// Before this existed there was no deletion path of any kind - a student could
    /// delete one project and nothing else, and two foreign keys were configured
    /// <c>Restrict</c>, so deleting a profile would have failed at the database.
    /// </summary>
    public interface IAccountDeletionService
    {
        /// <summary>
        /// Deletes the student profile belonging to <paramref name="userId"/> together with
        /// its projects, their AI evaluations, its applications and match scores, the
        /// messages the user sent or received, their notifications, and finally the
        /// identity record itself.
        /// </summary>
        /// <returns>False when no such user exists; true when the account was removed.</returns>
        Task<bool> DeleteStudentAccountAsync(string userId);
    }
}
