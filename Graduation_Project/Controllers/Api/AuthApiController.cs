using System.Security.Claims;
using Graduation_Project.DTOs.Api;
using Graduation_Project.Services;
using GraduationProject.DTOs.Auth;
using GraduationProject.Models.Identity;
using GraduationProject.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Graduation_Project.Controllers.Api
{
    [ApiController]
    [Route("api/auth")]
    public class AuthApiController : ControllerBase
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly JwtService _jwtService;
        private readonly IAuthService _authService;

        public AuthApiController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            JwtService jwtService,
            IAuthService authService)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _jwtService = jwtService;
            _authService = authService;
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ApiResponse.Fail("Geçersiz giriş bilgileri."));

            var user = await _userManager.FindByEmailAsync(dto.Email);
            if (user is null)
                return Unauthorized(ApiResponse.Fail("E-posta veya şifre hatalı."));

            var result = await _signInManager.CheckPasswordSignInAsync(user, dto.Password, lockoutOnFailure: false);
            if (!result.Succeeded)
                return Unauthorized(ApiResponse.Fail("E-posta veya şifre hatalı."));

            var roles = await _userManager.GetRolesAsync(user);
            var token = await _jwtService.GenerateTokenAsync(user);

            return Ok(ApiResponse<object>.Ok(new
            {
                token,
                fullName = user.FullName,
                email = user.Email,
                role = roles.FirstOrDefault() ?? "Unknown",
                expiresAt = DateTime.UtcNow.AddDays(1)
            }));
        }

        [HttpPost("register/student")]
        public async Task<IActionResult> RegisterStudent([FromBody] RegisterStudentDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ApiResponse.Fail("Geçersiz kayıt bilgileri."));

            var result = await _authService.RegisterStudentAsync(dto);
            if (!result.Succeeded)
                return BadRequest(ApiResponse.Fail(string.Join(", ", result.Errors.Select(e => e.Description))));

            return Ok(ApiResponse.Ok("Öğrenci kaydı başarıyla tamamlandı."));
        }

        [HttpPost("register/company")]
        public async Task<IActionResult> RegisterCompany([FromBody] RegisterCompanyDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ApiResponse.Fail("Geçersiz kayıt bilgileri."));

            var result = await _authService.RegisterCompanyAsync(dto);
            if (!result.Succeeded)
                return BadRequest(ApiResponse.Fail(string.Join(", ", result.Errors.Select(e => e.Description))));

            return Ok(ApiResponse.Ok("Şirket kaydı başarıyla tamamlandı. Admin onayı bekleniyor."));
        }

        [HttpGet("me")]
        [Authorize(AuthenticationSchemes = "Bearer")]
        public async Task<IActionResult> Me()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Unauthorized();

            var user = await _userManager.FindByIdAsync(userId);
            if (user is null) return NotFound();

            var roles = await _userManager.GetRolesAsync(user);

            return Ok(ApiResponse<object>.Ok(new
            {
                id = user.Id,
                fullName = user.FullName,
                email = user.Email,
                role = roles.FirstOrDefault(),
                roleType = user.RoleType.ToString()
            }));
        }
    }
}
