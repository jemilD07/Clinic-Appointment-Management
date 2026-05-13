using Microsoft.AspNetCore.Mvc;
using MVC.BAL;
using MVC.Models;
using MVC.Services;

namespace MVC.Controllers;

public class AdminController : Controller
{
    private readonly AdminHelper _adminHelper;
    private readonly RedisService _redisService;
    private readonly RabbitMQService _rabbit;
    private readonly ElasticsearchService _elasticsearchService;

    public AdminController(
        AdminHelper adminHelper,
        RedisService redisService,
        RabbitMQService rabbit,
        ElasticsearchService elasticsearchService)
    {
        _adminHelper = adminHelper;
        _redisService = redisService;
        _rabbit = rabbit;
        _elasticsearchService = elasticsearchService;
    }

    //  Views 

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Dashboard() => IsAdmin() ? View() : RedirectToHome();
    public IActionResult AllAppointments() => IsAdmin() ? View() : RedirectToHome();
    public IActionResult AllPatients() => IsAdmin() ? View() : RedirectToHome();

    //  Dashboard data 

    [HttpGet]
    public async Task<IActionResult> GetDashboardData()
    {
        if (!IsAdmin()) return RedirectToHome();

        var cached = await _redisService.GetAsync<DashboardData>(CacheKeys.Dashboard);
        if (cached != null) return Json(cached);

        var response = _adminHelper.GetDashboardData();
        await _redisService.SetAsync(CacheKeys.Dashboard, response, 5);
        return Json(response);
    }

    //  Elasticsearch sync

    [HttpGet]
    public async Task<IActionResult> SyncElastic()
    {
        if (!IsAdmin()) return RedirectToHome();
        try
        {
            await _adminHelper.SyncDatabaseToElasticsearch();
            return Ok(new { message = "Data synced to Elasticsearch successfully." });
        }
        catch (Exception ex) { return StatusCode(500, new { error = ex.Message }); }
    }

    //  Appointments 
    // Always use Elasticsearch when any filter or search is provided.


    [HttpGet]
    public async Task<IActionResult> GetAppointments(string? search, int? departmentId, string? status)
    {
        if (!IsAdmin()) return RedirectToHome();

        try
        {
            var results = await _elasticsearchService.FilterAppointmentsAsync(search, departmentId, status, null);
            return Json(results);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"⚠️ ES GetAppointments failed, falling back to DB: {ex.Message}");
            return Json(_adminHelper.GetAppointments(search, departmentId, status));
        }
    }

    //  Patients 

    [HttpGet]
    public async Task<IActionResult> GetPatients(string? search)
    {
        if (!IsAdmin()) return RedirectToHome();

        // No search term
        if (string.IsNullOrWhiteSpace(search))
            return Json(_adminHelper.GetPatients(null));

        try
        {
            var results = await _elasticsearchService.SearchPatientsAsync(search);
            return Json(results);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"⚠️ ES GetPatients failed, falling back to DB: {ex.Message}");
            return Json(_adminHelper.GetPatients(search));
        }
    }

    //  Departments

    [HttpGet]
    public IActionResult GetDepartments()
    {
        if (!IsAdmin()) return RedirectToHome();
        return Json(_adminHelper.GetDepartments());
    }

    //  Update status

    [HttpPost]
    public async Task<IActionResult> UpdateAppointmentStatus([FromBody] UpdateAppointmentStatusRequest request)
    {
        if (!IsAdmin()) return RedirectToHome();

        var requestedStatus = request.Status?.Trim();
        if (string.IsNullOrWhiteSpace(requestedStatus))
            return BadRequest(new { message = "Status is required." });
        if (requestedStatus != "Confirmed" && requestedStatus != "Cancelled")
            return BadRequest(new { message = "Invalid status." });

        try
        {
            if (!_adminHelper.UpdateAppointmentStatus(request.AppointmentId, requestedStatus))
                return NotFound(new { message = "Appointment not found." });

            await _redisService.RemoveAsync(CacheKeys.Dashboard);

            var formattedDate = DateTime.Parse(request.date).ToString("yyyy-MM-dd");

            await _rabbit.PublishNotification(new NotificationMessage
            {
                UserId = request.patientId,
                Message = $"📢 Status Update: Your appointment for {request.department} on {formattedDate} at {request.time} has been marked as '{requestedStatus}'."

            });

            return Ok(new { message = "Status updated successfully", appointmentId = request.AppointmentId });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }


    [HttpGet]
    public IActionResult GetLatestRecordIds()
    {
        if (!IsAdmin()) return RedirectToHome();
        try { return Json(_adminHelper.GetLatestRecordIds()); }
        catch (Exception ex) { return StatusCode(500, new { error = ex.Message }); }
    }

    //  Notifications

    public async Task<IActionResult> GetNotificationCount()
    {
        var count = await _redisService.GetAsync<long>("user_notification_count_0");
        return Json(count);
    }

    public async Task<IActionResult> GetNotifications()
    {
        const string key = "user_notifications_0";
        var list = await _redisService.GetAsync<List<NotificationMessage>>(key);
        await _redisService.RemoveAsync(key);
        await _redisService.SetAsync("user_notification_count_0", 0);
        return Json(list ?? new List<NotificationMessage>());
    }

    //  Helpers 

    private bool IsAdmin() => HttpContext.Session.GetString("Role") == "Admin";
    private IActionResult RedirectToHome() => RedirectToAction("Index", "Home");
}

public class UpdateAppointmentStatusRequest
{
    public int AppointmentId { get; set; }
    public string? Status { get; set; }
    public int patientId { get; set; }
    public string department { get; set; } = "";
    public string date { get; set; } = "";
    public string time { get; set; } = "";
}