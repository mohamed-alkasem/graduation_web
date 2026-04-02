using GraduationProject.DTOs.Auth;
using Microsoft.AspNetCore.Identity;

namespace GraduationProject.Services.Interfaces
{
    public interface IAuthService
    {
        Task<IdentityResult> RegisterStudentAsync(RegisterStudentDto dto);
        Task<IdentityResult> RegisterCompanyAsync(RegisterCompanyDto dto);
        Task<SignInResult> LoginAsync(LoginDto dto);
        Task<bool> UserExistsAsync(string email);
        Task<bool> ResetPasswordAsync(string email, string newPassword);
        Task LogoutAsync();
    }
}