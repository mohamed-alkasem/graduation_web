using GraduationProject.Data;
using GraduationProject.DTOs.Auth;
using GraduationProject.Models;
using GraduationProject.Models.Identity;
using GraduationProject.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GraduationProject.Services
{
    public class AuthService(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ApplicationDbContext context) : IAuthService
    {
        private readonly UserManager<ApplicationUser> _userManager = userManager;
        private readonly SignInManager<ApplicationUser> _signInManager = signInManager;
        private readonly ApplicationDbContext _context = context;

        public async Task<IdentityResult> RegisterStudentAsync(RegisterStudentDto dto)
        {
            var exists = await _userManager.Users.AnyAsync(x => x.Email == dto.Email);
            if (exists)
            {
                return IdentityResult.Failed(new IdentityError
                {
                    Description = "هذا البريد الإلكتروني مستخدم مسبقًا."
                });
            }

            var user = new ApplicationUser
            {
                FullName = dto.FullName,
                UserName = dto.Email,
                Email = dto.Email,
                PhoneNumber = dto.PhoneNumber,
                EmailConfirmed = true,
                RoleType = UserRole.Student
            };

            var result = await _userManager.CreateAsync(user, dto.Password);
            if (!result.Succeeded)
                return result;

            var roleResult = await _userManager.AddToRoleAsync(user, "Student");
            if (!roleResult.Succeeded)
                return roleResult;

            var studentProfile = new StudentProfile
            {
                UserId = user.Id,
                University = dto.University,
                Faculty = dto.Faculty,
                Major = dto.Major,
                AcademicYear = dto.AcademicYear
            };

            await _context.StudentProfiles.AddAsync(studentProfile);
            await _context.SaveChangesAsync();

            await _signInManager.SignInAsync(user, isPersistent: false);

            return result;
        }

        public async Task<IdentityResult> RegisterCompanyAsync(RegisterCompanyDto dto)
        {
            var exists = await _userManager.Users.AnyAsync(x => x.Email == dto.Email);
            if (exists)
            {
                return IdentityResult.Failed(new IdentityError
                {
                    Description = "هذا البريد الإلكتروني مستخدم مسبقًا."
                });
            }

            var user = new ApplicationUser
            {
                FullName = dto.FullName,
                UserName = dto.Email,
                Email = dto.Email,
                PhoneNumber = dto.PhoneNumber,
                EmailConfirmed = true,
                RoleType = UserRole.Company
            };

            var result = await _userManager.CreateAsync(user, dto.Password);
            if (!result.Succeeded)
                return result;

            var roleResult = await _userManager.AddToRoleAsync(user, "Company");
            if (!roleResult.Succeeded)
                return roleResult;

            var companyProfile = new CompanyProfile
            {
                UserId = user.Id,
                CompanyName = dto.CompanyName,
                Industry = dto.Industry,
                Description = dto.Description,
                WebsiteUrl = dto.WebsiteUrl,
                IsApproved = false
            };

            await _context.CompanyProfiles.AddAsync(companyProfile);
            await _context.SaveChangesAsync();

            await _signInManager.SignInAsync(user, isPersistent: false);

            return result;
        }

        public async Task<SignInResult> LoginAsync(LoginDto dto)
        {
            return await _signInManager.PasswordSignInAsync(
                dto.Email,
                dto.Password,
                dto.RememberMe,
                lockoutOnFailure: false);
        }
        public async Task<bool> UserExistsAsync(string email)
        {
            var user = await _userManager.FindByEmailAsync(email);
            return user != null;
        }

        public async Task<bool> ResetPasswordAsync(string email, string newPassword)
        {
            var user = await _userManager.FindByEmailAsync(email);
            if (user is null)
                return false;

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);

            var result = await _userManager.ResetPasswordAsync(user, token, newPassword);

            return result.Succeeded;
        }

        public async Task LogoutAsync()
        {
            await _signInManager.SignOutAsync();
        }
    }
}