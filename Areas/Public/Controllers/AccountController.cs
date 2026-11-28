using Clinic_Management_System.Options;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using System.Security.Cryptography;
using System.Text.Encodings.Web;

namespace Clinic_Management_System.Areas.Public.Controllers
{
    [Area("Public")]
    public class AccountController : Controller
    {
        private const int OtpValidMinutes = 10;
        private const int MaxOtpRequestsPerDay = 3;

        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IEmailSender _emailSender;
        private readonly IRepository<Patient> _patientRepository;
        private readonly IRepository<ApplicationUserOTP> _otpRepository;
        private readonly ApplicationDbContext _context;
        private readonly ClinicInfo _clinic;
        private readonly ILogger<AccountController> _logger;
        private readonly IClock _clock;

        public AccountController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IEmailSender emailSender,
            IRepository<Patient> patientRepository,
            IRepository<ApplicationUserOTP> otpRepository,
            ApplicationDbContext context,
            IOptions<ClinicInfo> clinic,
            ILogger<AccountController> logger,
            IClock clock)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _emailSender = emailSender;
            _patientRepository = patientRepository;
            _otpRepository = otpRepository;
            _context = context;
            _clinic = clinic.Value;
            _logger = logger;
            _clock = clock;
        }

        // ------------------------------------------------------------------ Register
        [HttpGet]
        public IActionResult Register()
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Home");

            return View(new SignUpVM());
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("auth")]
        public async Task<IActionResult> Register(SignUpVM model, CancellationToken cancellationToken)
        {
            if (model.DateOfBirth > _clock.ClinicToday)
                ModelState.AddModelError(nameof(model.DateOfBirth), "Date of birth can't be in the future.");

            if (!ModelState.IsValid)
                return View(model);

            var email = model.Email.Trim();
            ApplicationUser user;
            await using (var transaction = await _context.Database.BeginTransactionAsync(cancellationToken))
            {
                user = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    Name = model.Name.Trim(),
                    PhoneNumber = model.PhoneNumber.Trim(),
                    IsActive = true
                };

                var created = await _userManager.CreateAsync(user, model.Password);
                if (!created.Succeeded)
                {
                    AddErrors(created);
                    return View(model);
                }

                var addToRoleResult = await _userManager.AddToRoleAsync(user, SD.Patient_Role);
                if (!addToRoleResult.Succeeded)
                {
                    AddErrors(addToRoleResult);
                    return View(model);
                }

                await _patientRepository.AddAsync(new Patient
                {
                    UserId = user.Id,
                    DateOfBirth = model.DateOfBirth,
                    Gender = model.Gender,
                    BloodType = model.BloodType
                }, cancellationToken);
                await _patientRepository.CommitAsync(cancellationToken);

                await transaction.CommitAsync(cancellationToken);
            }

            try
            {
                await SendConfirmationEmailAsync(user);
                TempData["success-notification"] = "Your account has been created. We sent a confirmation link to your email.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Sending the confirmation email failed for a new account.");
                TempData["error-notification"] = "Your account was created, but we couldn't send the confirmation email. Use \"Resend confirmation email\" below.";
            }

            return RedirectToAction(nameof(Login));
        }

        // ------------------------------------------------------------------ Login 
        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Home");

            return View(new SignInVM { ReturnUrl = returnUrl });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("auth")]
        public async Task<IActionResult> Login(SignInVM model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var login = model.UserOrEmail.Trim();
            var user = await _userManager.FindByEmailAsync(login) ?? await _userManager.FindByNameAsync(login);

            if (user is null)
            {
                ModelState.AddModelError(string.Empty, "Invalid login attempt.");
                return View(model);
            }

            var result = await _signInManager.CheckPasswordSignInAsync(user, model.Password, lockoutOnFailure: true);

            if (result.IsLockedOut)
            {
                ModelState.AddModelError(string.Empty, "Your account is temporarily locked because of too many failed attempts. Please try again later.");
                return View(model);
            }

            if (result.IsNotAllowed && !user.EmailConfirmed)
            {
                ModelState.AddModelError(string.Empty, "Please confirm your email first. Use \"Resend confirmation email\" if you didn't get the link.");
                return View(model);
            }

            if (!result.Succeeded)
            {
                ModelState.AddModelError(string.Empty, "Invalid login attempt.");
                return View(model);
            }

            if (!user.EmailConfirmed)
            {
                ModelState.AddModelError(string.Empty, "Please confirm your email first. Use \"Resend confirmation email\" if you didn't get the link.");
                return View(model);
            }

            if (!user.IsActive)
            {
                ModelState.AddModelError(string.Empty, "Your account has been deactivated. Please contact the clinic.");
                return View(model);
            }

            await _signInManager.SignInAsync(user, new AuthenticationProperties { IsPersistent = model.RememberMe });

            return await RedirectAfterLoginAsync(user, model.ReturnUrl);
        }

        // ------------------------------------------------------------------ Login / AccessDenied

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }

        // ------------------------------------------------------------------ Email confirmation
        [HttpGet]
        public async Task<IActionResult> ConfirmEmail(string? userId, string? token)
        {
            var user = string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(token)
                ? null
                : await _userManager.FindByIdAsync(userId);

            var result = user is null ? null : await _userManager.ConfirmEmailAsync(user, token!);

            if (result is { Succeeded: true })
                TempData["success-notification"] = "Your email has been confirmed. You can sign in now.";
            else
                TempData["error-notification"] = "This confirmation link is invalid or has expired. Request a new one below.";

            return RedirectToAction(nameof(Login));
        }

        [HttpGet]
        public IActionResult ResendConfirmation()
        {
            return View(new ResendConfirmationVM());
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("auth")]
        public async Task<IActionResult> ResendConfirmation(ResendConfirmationVM model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = await _userManager.FindByEmailAsync(model.Email.Trim());

            if (user is not null && !user.EmailConfirmed && user.IsActive)
            {
                try { await SendConfirmationEmailAsync(user); }
                catch (Exception ex) { _logger.LogError(ex, "Resending the confirmation email failed."); }
            }

            TempData["success-notification"] = "If this email belongs to an account that isn't confirmed yet, we've sent a new confirmation link.";
            return RedirectToAction(nameof(Login));
        }

        // ------------------------------------------------------------------ Forgot password

        #region Forget Password
        [HttpGet]
        public IActionResult ForgotPassword()
        {
            return View(new ForgotPasswordVM());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("auth")]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordVM model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
                return View(model);

            var email = model.Email.Trim();
            var user = await _userManager.FindByEmailAsync(email);

            if (user is not null && user.IsActive)
            {
                try { await SendResetCodeAsync(user, cancellationToken); }
                catch (Exception ex) { _logger.LogError(ex, "Sending the password reset code failed."); }
            }

            TempData["otp-email"] = email;
            return RedirectToAction(nameof(VerifyOtp));
        }

        [HttpGet]
        public IActionResult VerifyOtp()
        {
            if (TempData["otp-email"] is not string email || string.IsNullOrWhiteSpace(email))
                return RedirectToAction(nameof(ForgotPassword));

            return View(new VerifyOtpVM { Email = email });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("auth")]
        public async Task<IActionResult> VerifyOtp(VerifyOtpVM model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
                return View(model);

            const string invalidMessage = "This code is invalid or has expired. Check the code, or request a new one.";

            var user = await _userManager.FindByEmailAsync(model.Email.Trim());
            if (user is null || !user.IsActive)
            {
                ModelState.AddModelError(nameof(model.Code), invalidMessage);
                return View(model);
            }

            if (await _userManager.IsLockedOutAsync(user))
            {
                ModelState.AddModelError(nameof(model.Code), "Too many attempts. Please try again later.");
                return View(model);
            }

            var now = _clock.UtcNow;
            var validCodes = await _otpRepository.GetAsync(
                o => o.ApplicationUserId == user.Id && o.ValidTo > now,
                tracked: true,
                cancellationToken: cancellationToken);

            var match = validCodes.FirstOrDefault(o => o.OTP == model.Code);
            if (match is null)
            {
                await _userManager.AccessFailedAsync(user);
                ModelState.AddModelError(nameof(model.Code), invalidMessage);
                return View(model);
            }

            match.ValidTo = now;
            await _otpRepository.CommitAsync(cancellationToken);
            await _userManager.ResetAccessFailedCountAsync(user);

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            return View("ResetPassword", new ResetPasswordVM { UserId = user.Id, Token = token });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordVM model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = await _userManager.FindByIdAsync(model.UserId);
            if (user is null || !user.IsActive)
            {
                TempData["error-notification"] = "We couldn't reset the password. Please start again.";
                return RedirectToAction(nameof(ForgotPassword));
            }

            var result = await _userManager.ResetPasswordAsync(user, model.Token, model.Password);
            if (!result.Succeeded)
            {
                if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken)))
                {
                    TempData["error-notification"] = "This reset session has expired. Please start again.";
                    return RedirectToAction(nameof(ForgotPassword));
                }
                AddErrors(result);
                return View(model);
            }

            await _userManager.SetLockoutEndDateAsync(user, null);
            await _userManager.ResetAccessFailedCountAsync(user);

            TempData["success-notification"] = "Your password has been changed. You can sign in now.";
            return RedirectToAction(nameof(Login));
        }

        #endregion


        // ------------------------------------------------------------------ helpers
        private async Task<IActionResult> RedirectAfterLoginAsync(ApplicationUser user, string? returnUrl)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return LocalRedirect(returnUrl);

            var roles = await _userManager.GetRolesAsync(user);

            if (roles.Contains(SD.Super_Admin_Role))
                return RedirectToAction("Index", "Dashboard", new { area = "Admin" });

            if (roles.Contains(SD.Admin_Role))
                return RedirectToAction("Index", "Dashboard", new { area = "Admin" });

            if (roles.Contains(SD.Doctor_Role))
                return RedirectToAction("Index", "Dashboard", new { area = "Doctors" });

            if (roles.Contains(SD.Patient_Role))
                return RedirectToAction("Index", "Dashboard", new { area = "Patients" });

            return RedirectToAction("Index", "Home");
        }

        private async Task SendConfirmationEmailAsync(ApplicationUser user)
        {
            var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
            var link = Url.Action(nameof(ConfirmEmail), "Account", new { area = "Public", userId = user.Id, token }, Request.Scheme);

            var encoder = HtmlEncoder.Default;
            var body =
                $"<h2>Welcome to {encoder.Encode(_clinic.Name)}, {encoder.Encode(user.Name)}!</h2>" +
                $"<p>Please confirm your email address by clicking <a href=\"{encoder.Encode(link!)}\">this link</a>.</p>" +
                "<p>If you didn't create this account, you can ignore this email.</p>";

            await _emailSender.SendEmailAsync(user.Email!, $"{_clinic.Name} - confirm your email", body);
        }

        private async Task SendResetCodeAsync(ApplicationUser user, CancellationToken cancellationToken)
        {
            var since = _clock.UtcNow.AddHours(-24);
            var recent = (await _otpRepository.CountAsync(
                o => o.ApplicationUserId == user.Id && o.CreateAt > since,
                cancellationToken: cancellationToken));

            if (recent >= MaxOtpRequestsPerDay)
            {
                _logger.LogWarning("Too many password reset codes requested for one account.");
                return;
            }

            var code = RandomNumberGenerator.GetInt32(100_000, 1_000_000).ToString();

            await _otpRepository.AddAsync(new ApplicationUserOTP
            {
                ApplicationUserId = user.Id,
                OTP = code,
                CreateAt = _clock.UtcNow,
                ValidTo = _clock.UtcNow.AddMinutes(OtpValidMinutes)
            }, cancellationToken);
            await _otpRepository.CommitAsync(cancellationToken);

            var encoder = HtmlEncoder.Default;
            var body =
                $"<p>Hi {encoder.Encode(user.Name)},</p>" +
                $"<p>Your {encoder.Encode(_clinic.Name)} verification code is:</p>" +
                $"<h1 style=\"letter-spacing: 6px;\">{code}</h1>" +
                $"<p>It is valid for {OtpValidMinutes} minutes. If you didn't ask for it, you can ignore this email.</p>";

            await _emailSender.SendEmailAsync(user.Email!, $"{_clinic.Name} - your verification code", body);
        }

        private void AddErrors(IdentityResult result)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
        }
    }
}