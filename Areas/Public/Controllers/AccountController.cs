using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace Clinic_Management_System.Areas.Public.Controllers
{
    [Area("Public")]
    public class AccountController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IEmailSender _emailSender;
        private readonly IRepository<Patient> _patientRepository;
        private readonly IRepository<ApplicationUserOTP> _applicationUserOTPRepository;

        public AccountController(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager, IEmailSender emailSender, IRepository<Patient> patientRepository, IRepository<ApplicationUserOTP> applicationUserOTPRepository)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _emailSender = emailSender;
            _patientRepository = patientRepository;
            _applicationUserOTPRepository = applicationUserOTPRepository;
        }

        [HttpGet]
        public IActionResult Register()
        {
            if(User.Identity!.IsAuthenticated)
            {
            //ADD toster notification
                return RedirectToAction("Index", "Home");
            }
            return View();
        }
        [HttpPost]
        public async Task<IActionResult> Register(RegisterPatientVM registerPatientVM, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return View(registerPatientVM);
            }

            var user = new ApplicationUser
            {
                UserName = registerPatientVM.Email,
                Email = registerPatientVM.Email,
                Name = registerPatientVM.Name,
                PhoneNumber = registerPatientVM.PhoneNumber,
                IsActive = true,
            };
            var result = await _userManager.CreateAsync(user, registerPatientVM.Password);

            if (!result.Succeeded)
            {
                foreach (var item in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, item.Description);
                }
                return View(registerPatientVM);
            }
            // Send email confirmation link
            var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
            var link = Url.Action(nameof(ConfirmEmail), "Account", new { area = "Public", token, userId = user.Id }, Request.Scheme);
            await _emailSender.SendEmailAsync(user.Email, $"Hi {user.Name}, welcome to our clinic!", $"<h1>Confirm Your Email By Clicking <a href='{link}'>Here</a></h1>");

            var addToRoleResult = await _userManager.AddToRoleAsync(user, SD.Patient_Role);

            var patient = new Patient
            {
                UserId = user.Id,
                DateOfBirth = registerPatientVM.DateOfBirth,
                Gender = registerPatientVM.Gender,
                BloodType = registerPatientVM.BloodType,
            };
            await _patientRepository.AddAsync(patient, cancellationToken);
            await _patientRepository.CommitAsync(cancellationToken);

            return RedirectToAction(nameof(Login));
        }

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity!.IsAuthenticated)
            {
            //ADD toster notification
                return RedirectToAction("Index", "Home");
            }

            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Login(LoginVM loginVM)
        {
            if (!ModelState.IsValid)
            {
                return View(loginVM);
            }

            var userInput = loginVM.UserOREmail?.Trim();
            var user = await _userManager.FindByEmailAsync(userInput);
            if (user == null)
            {
                user = await _userManager.FindByNameAsync(userInput);
                if (user == null)
                {
                    ModelState.AddModelError(string.Empty, "Invalid login attempt.");
                    return View(loginVM);
                }
            }

            var result = await _signInManager.PasswordSignInAsync(user, loginVM.Password, loginVM.RememberMe, lockoutOnFailure: true);
            if (!result.Succeeded)
            {
                if (result.IsLockedOut)
                {
                    ModelState.AddModelError(string.Empty, "Your account is locked out. Please try again later.");
                    return View(loginVM);
                }
                else if (!user.EmailConfirmed)
                {
                    ModelState.AddModelError(string.Empty, "Please Confirm Your Email First!!");
                    return View(loginVM);
                }
                else
                {
                    ModelState.AddModelError(string.Empty, "Invalid login attempt.");
                    return View(loginVM);
                }
            }

            if (loginVM.ReturnUrl is not null && Url.IsLocalUrl(loginVM.ReturnUrl))
            {
                return Redirect(loginVM.ReturnUrl);
            }

            var roles = await _userManager.GetRolesAsync(user!);
            if (roles.Contains(SD.Admin_Role))
                return RedirectToAction("Index", "Dashboard", new { area = "Admin" });

            if (roles.Contains(SD.Doctor_Role))
                return RedirectToAction("Index", "Dashboard", new { area = "Doctors" });

            return RedirectToAction("Index", "Dashboard", new { area = "Patients" });
        }

            [HttpPost]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction(nameof(Login));
        }

        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }

        #region Forget Password
        [HttpGet]
        public IActionResult ForgetPassword()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> ForgetPassword(string email)
        {
            if (!ModelState.IsValid)
                return View(model: email);

            var user = await _userManager.FindByEmailAsync(email);
            if (user is null)
            {
                ModelState.AddModelError(string.Empty, "Invalid User Name / Email");
                return View(model: email);
            }

            var userOTPs = await _applicationUserOTPRepository.GetAsync(e => e.ApplicationUserId == user.Id);
            var totalOTPs = userOTPs.Count(e => (DateTime.UtcNow - e.CreateAt).TotalHours < 24);
            if (totalOTPs > 3)
            {
                ModelState.AddModelError(string.Empty, "Too Many Attemps");
                return View(model: email);
            }

            var otp = new Random().Next(1000, 9999).ToString();
            await _applicationUserOTPRepository.AddAsync(new()
            {
                ApplicationUserId = user.Id,
                CreateAt = DateTime.UtcNow,
                OTP = otp,
                ValidTo = DateTime.UtcNow.AddMinutes(10)
            });
            await _applicationUserOTPRepository.CommitAsync();
            await _emailSender.SendEmailAsync(user.Email, $"Hi {user.Name}, welcome to our clinic!", $"<h1>Your OTP is: {otp}</h1>");

            return RedirectToAction(nameof(ValidateOTP), new { userId = user.Id });
        }

        [HttpGet]
        public IActionResult ValidateOTP(string userId)
        {
            return View(model: userId);
        }

        [HttpPost]
        public async Task<IActionResult> ValidateOTP(string userId, string otp)
        {
            var result = await _applicationUserOTPRepository.GetOneAsync(e => e.ApplicationUserId == userId && e.OTP == otp && e.ValidTo > DateTime.UtcNow);
            if (result is null)
            {
                ModelState.AddModelError(string.Empty, "Invalid OTP");
                return View(model: userId);
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user is null)
            {
                ModelState.AddModelError(string.Empty, "Invalid User");
                return View(model: userId);
            }

            return RedirectToAction(nameof(RestPassword), new { userId = user.Id });
        }

        [HttpGet]
        public IActionResult RestPassword(string userId)
        {
            return View(new RestPasswordVM { UserId = userId });
        }

        [HttpPost]
        public async Task<IActionResult> RestPassword(RestPasswordVM restPasswordVM)
        {
            var user = await _userManager.FindByIdAsync(restPasswordVM.UserId);
            if (user is null)
            {
                ModelState.AddModelError(string.Empty, "Invalid User");
                return View(restPasswordVM);
            }

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);

            var result = await _userManager.ResetPasswordAsync(user, token, restPasswordVM.Password);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                return View(restPasswordVM);
            }

            return RedirectToAction(nameof(Login));
        }

        #endregion


        [HttpGet]
        public IActionResult ResendEmailConfirmation()
        {
            return View();
        }
        [HttpPost]
        public async Task<IActionResult> ResendEmailConfirmation(string email)
        {
            var user = await _userManager.FindByEmailAsync(email);
            if (user is null)
            {
                TempData["error-notification"] = "Invalid Email";
                return View(email);
            }

            if(user.EmailConfirmed)
            {
                TempData["error-notification"] = "Email Already Confirmed";
                return View();
            }

            var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
            var link = Url.Action(nameof(ConfirmEmail), "Account", new { area = "Public", token, userId = user.Id }, Request.Scheme);
            await _emailSender.SendEmailAsync(user.Email, $"Hi {user.Name}, welcome to our clinic!", $"<h1>Confirm Your Email By Clicking <a href='{link}'>Here</a></h1>");
            TempData["success-notification"] = "Email Confirmation Sent Successfully";
            return RedirectToAction(nameof(Login));
        }

        public async Task<IActionResult> ConfirmEmail(string userId, string token)
        {
            var user = await _userManager.FindByIdAsync(userId);

            if (user is null)
            {
                TempData["error-notification"] = "Invalid User Cred.";
                return RedirectToAction(nameof(Login));
            }

                var result = await _userManager.ConfirmEmailAsync(user, token);

            if (!result.Succeeded)
                TempData["error-notification"] = "Invalid OR Expired Token";
            else
                TempData["success-notification"] = "Confirm Email Successfully";

            return RedirectToAction(nameof(Login));
        }
    }
}
