using Graduation_Project.Services.Interfaces;
using GraduationProject.Data;
using Microsoft.EntityFrameworkCore;

namespace Graduation_Project.Services
{
    /// <summary>
    /// Deletes a student's account and everything derived from it.
    ///
    /// Two deletions are done explicitly rather than by cascade, because the cascade
    /// cannot reach them:
    ///
    /// 1. <c>Message</c> references <c>ApplicationUser</c> twice (sender and receiver)
    ///    with <c>Restrict</c>. Those two keys are deliberately left as they are -
    ///    making them cascade as well would give SQL Server two cascade paths into
    ///    Messages and the constraint would be rejected outright.
    /// 2. The <c>CvFilePath</c> files on disk are not database rows at all.
    ///    <see cref="DeleteStudentAccountAsync"/> does not touch the filesystem; see the
    ///    note in CHANGES.md.
    ///
    /// Everything else is reached by cascade: StudentProfile to Projects to
    /// ProjectEvaluations, StudentProfile to Applications (changed from Restrict to
    /// Cascade by migration <c>CascadeStudentDeletion</c>) to Messages, and
    /// ApplicationUser to Notifications.
    /// </summary>
    public class AccountDeletionService : IAccountDeletionService
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<AccountDeletionService> _logger;

        public AccountDeletionService(
            ApplicationDbContext db,
            ILogger<AccountDeletionService> logger)
        {
            _db = db;
            _logger = logger;
        }

        public async Task<bool> DeleteStudentAccountAsync(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
                return false;

            var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user is null)
                return false;

            // Transactions only where the provider has them: the integration tests run on
            // the in-memory provider, which has none, and would throw here.
            var transaction = _db.Database.IsRelational()
                ? await _db.Database.BeginTransactionAsync()
                : null;

            try
            {
                var profile = await _db.StudentProfiles
                    .FirstOrDefaultAsync(p => p.UserId == userId);

                // Messages first - their foreign keys to the user are Restrict, so the
                // user row cannot go while any message references it.
                var messages = await _db.Messages
                    .Where(m => m.SenderUserId == userId || m.ReceiverUserId == userId)
                    .ToListAsync();

                if (messages.Count > 0)
                    _db.Messages.RemoveRange(messages);

                if (profile is not null)
                    _db.StudentProfiles.Remove(profile);

                await _db.SaveChangesAsync();

                // Separate save: the profile and its dependents must be gone before the
                // identity row, which StudentProfile.UserId still restricts.
                _db.Users.Remove(user);
                await _db.SaveChangesAsync();

                if (transaction is not null)
                    await transaction.CommitAsync();

                // The user id is logged; no personal data is.
                _logger.LogInformation(
                    "Student account {UserId} deleted with all derived records.", userId);

                return true;
            }
            catch
            {
                if (transaction is not null)
                    await transaction.RollbackAsync();

                throw;
            }
            finally
            {
                if (transaction is not null)
                    await transaction.DisposeAsync();
            }
        }
    }
}
