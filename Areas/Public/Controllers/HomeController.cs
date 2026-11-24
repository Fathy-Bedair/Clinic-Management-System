using Clinic_Management_System.Options;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using System.Text.Encodings.Web;

namespace Clinic_Management_System.Areas.Public.Controllers
{
    [Area("Public")]
    public class HomeController : Controller
    {
        private readonly IRepository<Specialization> _specializationRepository;
        private readonly IEmailSender _emailSender;
        private readonly ClinicInfo _clinic;
        private readonly ILogger<HomeController> _logger;

        public HomeController(
            IRepository<Specialization> specializationRepository,
            IEmailSender emailSender,
            IOptions<ClinicInfo> clinic,
            ILogger<HomeController> logger)
        {
            _specializationRepository = specializationRepository;
            _emailSender = emailSender;
            _clinic = clinic.Value;
            _logger = logger;
        }
        // ------------------------------------------------------------------ Home
        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            var specializations = await _specializationRepository.GetAsync(
                orderBy: query => query.OrderBy(s => s.Name),
                tracked: false,
                cancellationToken: cancellationToken);

            var model = new HomeIndexVM
            {
                Specializations = specializations
                    .Select(s => new SpecializationCardVM { Id = s.Id, Name = s.Name, Description = s.Description })
                    .ToList()
            };

            return View(model);
        }

        // ------------------------------------------------------------------ About
        public IActionResult About()
        {
            return View();
        }

        // ------------------------------------------------------------------ Contact
        [HttpGet]
        public IActionResult Contact()
        {
            return View(new ContactVM());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Contact(ContactVM model)
        {
            if (!string.IsNullOrEmpty(model.Website))
            {
                TempData["success-notification"] = "Thank you! Your message has been sent.";
                return RedirectToAction(nameof(Contact));
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            if (string.IsNullOrWhiteSpace(_clinic.Email))
            {
                _logger.LogWarning("The contact form was used but Clinic:Email is not set in appsettings.json.");
                ModelState.AddModelError(string.Empty, "The contact form is not available right now. Please call us instead.");
                return View(model);
            }

            var encoder = HtmlEncoder.Default;
            var messageHtml = encoder.Encode(model.Message.Trim())
                .Replace("\r\n", "<br>")
                .Replace("\n", "<br>");

            var body =
                "<h3>New message from the website contact form</h3>" +
                $"<p><strong>From:</strong> {encoder.Encode(model.Name.Trim())}<br>" +
                $"<strong>Email (reply to):</strong> {encoder.Encode(model.Email.Trim())}</p>" +
                $"<p>{messageHtml}</p>";

            var subject = $"[Clinic Management System] {model.Subject.Trim().ReplaceLineEndings(" ")}";

            try
            {
                await _emailSender.SendEmailAsync(_clinic.Email, subject, body);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Sending the contact form email failed.");
                ModelState.AddModelError(string.Empty, "We couldn't send your message right now. Please try again later or call us.");
                return View(model);
            }

            TempData["success-notification"] = "Thank you! Your message has been sent. We'll get back to you soon.";
            return RedirectToAction(nameof(Contact));
        }
    }
}
