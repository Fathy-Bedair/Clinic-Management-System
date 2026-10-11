using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace Clinic_Management_System.Areas.Public.Controllers
{
    [Area("Public")]
    public class HomeController : Controller
    {
        private readonly IRepository<Specialization> _specializationRepository;
        private readonly IEmailSender _emailSender;
        private readonly IConfiguration _configuration;

        public HomeController(IRepository<Specialization> specializationRepository, IEmailSender emailSender, IConfiguration configuration)
        {
            _specializationRepository = specializationRepository;
            _emailSender = emailSender;
            _configuration = configuration;
        }

        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            var Specializations = await _specializationRepository.GetAsync(tracked: false, orderBy: s => s.OrderBy(s => s.Name), cancellationToken: cancellationToken);
            return View(Specializations.ToList());
        }

        public IActionResult About()
        {
            return View();
        }

        [HttpGet]
        public IActionResult Contact()
        {
            return View(new ContactVM());
        }

        [HttpPost]
        public async Task<IActionResult> Contact(ContactVM contactVM)
        {
            if (!ModelState.IsValid)
            {
                return View(contactVM);
            }

            var clinicEmail = _configuration["EmailSettings:Email"];

            string messageBody = $@"
                <div style='direction: rtl; text-align: right; font-family: Arial;'>
                    <h3>A new message from the ""Contact Us"" page.</h3>
                    <p><strong>Sender's Name:</strong> {contactVM.Name}</p>
                    <p><strong>Email Address:</strong> {contactVM.Email}</p>
                    <hr />
                    <h4>Message Details:</h4>
                    <p>{contactVM.Message}</p>
                </div>
            ";
            await _emailSender.SendEmailAsync(clinicEmail, $"Communication Message: {contactVM.Subject}", messageBody);
            TempData["ContactSuccess"] = "Your message has been sent. Thank you!";
            return RedirectToAction(nameof(Contact));
        }

    }
}
