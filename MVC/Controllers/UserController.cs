using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using MVC.BAL;
using MVC.Models;
using MVC.Services;

namespace MVC.Controllers;

public class UserController : Controller
{
    private readonly UserHelper _userHelper;
    private readonly RedisService _redisService;
    private readonly RabbitMQService _rabbit;

    public UserController(UserHelper userHelper, RedisService redisService, RabbitMQService rabbit)
    {
        _userHelper = userHelper;
        _redisService = redisService;
        _rabbit = rabbit;
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult BookAppointment()
    {
        var role = HttpContext.Session.GetString("Role") ?? "";

        if (role != "Patient")
            return RedirectToAction("Index", "Home");

        var departments = _userHelper.GetDepartments();
        ViewBag.DepartmentsJson = JsonSerializer.Serialize(departments);

        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Dashboard()
    {
        var role = HttpContext.Session.GetString("Role") ?? "";

        if (role != "Patient")
            return RedirectToAction("Index", "Home");

        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult MyAppointments()
    {
        var role = HttpContext.Session.GetString("Role") ?? "";

        if (role != "Patient")
            return RedirectToAction("Index", "Home");

        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Reschedule(int id, string date, string time)
    {
        var role = HttpContext.Session.GetString("Role") ?? "";

        if (role != "Patient")
            return RedirectToAction("Index", "Home");

        var result = _userHelper.RescheduleAppointment(id, date, time);

        if (result)
        {
            var patientName = HttpContext.Session.GetString("Name") ?? "A Patient";
            var notification = new NotificationMessage
            {
                UserId = 0,
                Message = $"📅 Reschedule: {patientName} has rescheduled their appointment (ID: {id}) to {date} at {time}."
            };

            await _rabbit.PublishNotification(notification);

            // Clear Admin Dashboard Cache
            await _redisService.RemoveAsync(CacheKeys.Dashboard);
        }

        return Ok();
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(int id)
    {
        var role = HttpContext.Session.GetString("Role") ?? "";

        if (role != "Patient")
            return RedirectToAction("Index", "Home");

        _userHelper.CancelAppointment(id);

        // Notify Admin
        var patientName = HttpContext.Session.GetString("Name") ?? "A Patient";
        var notification = new NotificationMessage
        {
            UserId = 0,
            Message = $"❌ Cancellation: {patientName} has cancelled their appointment (ID: {id})."
        };
        await _rabbit.PublishNotification(notification);

        // Clear Admin Dashboard Cache
        await _redisService.RemoveAsync(CacheKeys.Dashboard);

        return Json(new { success = true });
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult GetRecentAppointments()
    {
        var role = HttpContext.Session.GetString("Role") ?? "";

        if (role != "Patient")
            return RedirectToAction("Index", "Home");

        int patientId = Convert.ToInt32(HttpContext.Session.GetInt32("Id"));

        var data = _userHelper.GetRecentAppointments(patientId);

        return Json(data);
    }

    [HttpGet]
    public IActionResult GetBookedSlots(int departmentId, string date)
    {
        var role = HttpContext.Session.GetString("Role") ?? "";

        if (role != "Patient")
            return RedirectToAction("Index", "Home");

        int patientId = Convert.ToInt32(HttpContext.Session.GetInt32("Id"));

        var booked = _userHelper.GetBookedSlots(departmentId, patientId, date);

        return Json(booked);
    }

    [HttpPost]
    public async Task<IActionResult> BookAppointment([FromBody] AppointmentModel model)
    {
        Console.WriteLine(model.c_Time);
        var role = HttpContext.Session.GetString("Role") ?? "";

        if (role != "Patient")
            return RedirectToAction("Index", "Home");

        model.c_PatientId = Convert.ToInt32(HttpContext.Session.GetInt32("Id"));

        var result = _userHelper.BookAppointment(model);

        if (result.success)
        {
            var patientName = HttpContext.Session.GetString("Name") ?? "A Patient";
            var notification = new NotificationMessage
            {
                UserId = 0,
                Message = $"✨ New Booking: {patientName} has booked a new appointment for {model.c_Date:dd MMM yyyy} at {model.c_Time}."
            };

            await _rabbit.PublishNotification(notification);

            // Clear Admin Dashboard Cache
            await _redisService.RemoveAsync(CacheKeys.Dashboard);

            TempData["message"] = "Appointment booked! Booking email sent successfully.";
        }

        return Json(new
        {
            success = result.success,
            message = result.message
        });
    }

    // Notification(Count)
    public async Task<IActionResult> GetNotificationCount()
    {
        int userId = HttpContext.Session.GetInt32("Id") ?? 0;

        var count = await _redisService.GetAsync<long>($"user_notification_count_{userId}");

        return Json(count);
    }


    // Notification(Message)
    public async Task<IActionResult> GetNotifications()
    {
        int userId = HttpContext.Session.GetInt32("Id") ?? 0;

        var key = $"user_notifications_{userId}";
        var list = await _redisService.GetAsync<List<NotificationMessage>>(key);

        // CLEAR notifications after reading
        await _redisService.RemoveAsync(key);

        // Reset count
        await _redisService.SetAsync($"user_notification_count_{userId}", 0);

        return Json(list ?? new List<NotificationMessage>());
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel
        {
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
        });
    }
}
