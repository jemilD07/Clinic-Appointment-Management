using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using LoginReg.BAL;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using MVC.Models;

namespace LoginReg.Controllers
{

    public class AuthController : Controller
    {
        private readonly ILogger<AuthController> _logger;
        private readonly AuthHelper _helper;

        public AuthController(ILogger<AuthController> logger, AuthHelper helper)
        {
            _logger = logger;
            _helper = helper;
        }

        public IActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Register(PatientModel patient)
        {
            if (patient.c_ImageFile != null && patient.c_ImageFile.Length > 0)
            {
                var fileName = Guid.NewGuid().ToString() + Path.GetExtension(patient.c_ImageFile.FileName);
                patient.c_Image = fileName;

                var folder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "photos");

                if (!Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                var path = Path.Combine(folder, fileName);

                using (var stream = new FileStream(path, FileMode.Create))
                {
                    await patient.c_ImageFile.CopyToAsync(stream);
                }
            }
            else
            {
                patient.c_Image = string.Empty;
            }

            var res = await _helper.Register(patient);

            if (res == 1)
            {
                TempData["message"] = "Registration successful! Welcome email sent.";
                return RedirectToAction("Login", "Auth");
            }
            else if (res == 0)
            {
                TempData["error"] = "User with this email already exists.";
                return RedirectToAction("Register", "Auth");
            }
            else
            {
                TempData["error"] = "There was an error while processing your registration.";
                return RedirectToAction("Register", "Auth");
            }
        }
        [HttpGet]
        public IActionResult Login()
        {
            // If user is already logged in, redirect to their dashboard instead of clearing and showing login
            var role = HttpContext.Session.GetString("Role");
            if (!string.IsNullOrEmpty(role))
            {
                if (role == "Admin") return RedirectToAction("DashBoard", "Admin");
                return RedirectToAction("Dashboard", "User");
            }

            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Login(LoginModel login)
        {
            PatientModel patient = await _helper.Login(login);

            if (patient != null && patient.c_PatientId != 0)
            {

                HttpContext.Session.SetInt32("Id", patient.c_PatientId);
                HttpContext.Session.SetString("Name", patient.c_Name);
                HttpContext.Session.SetString("Role", patient.c_Role);
                HttpContext.Session.SetString("Image", patient.c_Image);

                if (patient.c_Role == "Admin")
                {
                    TempData["message"] = "Login successfully";
                    return RedirectToAction("Dashboard", "Admin");
                }
                else
                {
                    TempData["message"] = "Login successfully";
                    return RedirectToAction("Dashboard", "User");
                }
            }
            else
            {
                TempData["error"] = "Invalid Credentials";
                return RedirectToAction("Login", "Auth");
            }
        }

        [HttpGet]
        public async Task<IActionResult> getAllState()
        {
            var list = await _helper.GetAllState();
            return Json(list);
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View("Error!");
        }

        [HttpGet]
        public async Task<IActionResult> GetCities(int StateId)
        {
            var cities = await _helper.GetCities(StateId);
            return Json(cities ?? new List<CityModel>());
        }
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            
            // Prevent back button after logout
            Response.Headers["Cache-Control"] = "no-cache, no-store, must-revalidate";
            Response.Headers["Pragma"] = "no-cache";
            Response.Headers["Expires"] = "0";

            TempData["message"] = "Logout successfully";
            return RedirectToAction("Login", "Auth");
        }
    }
}