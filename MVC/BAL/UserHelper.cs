using Npgsql;
using MVC.Models;
using MVC.Services;
using System.IO;
using Microsoft.AspNetCore.Hosting;

namespace MVC.BAL;

public class UserHelper
{
    private readonly NpgsqlConnection _conn;
    private readonly RabbitMQService _rabbitMQService;
    private readonly ElasticsearchService _elasticsearchService;
    private readonly IWebHostEnvironment _env;

    public UserHelper(
        NpgsqlConnection conn,
        RabbitMQService rabbitMQService,
        IWebHostEnvironment env,
        ElasticsearchService elasticsearchService)
    {
        _conn = conn;
        _rabbitMQService = rabbitMQService;
        _env = env;
        _elasticsearchService = elasticsearchService;
    }

    public List<DepartmentModel> GetDepartments()
    {
        var list = new List<DepartmentModel>();
        try
        {
            if (_conn.State != System.Data.ConnectionState.Open) _conn.Open();
            using var cmd = new NpgsqlCommand("SELECT c_departmentid, c_departname FROM t_department ORDER BY c_departmentid", _conn);
            using var r = cmd.ExecuteReader();
            while (r.Read())
                list.Add(new DepartmentModel { c_DepartmentId = r.GetInt32(0), c_DepartmentName = r.GetString(1) });
        }
        catch (Exception ex) { Console.WriteLine("❌ GetDepartments: " + ex.Message); }
        finally { if (_conn.State == System.Data.ConnectionState.Open) _conn.Close(); }
        return list;
    }

    public List<string> GetBookedSlots(int departmentId, int patientId, string date)
    {
        var booked = new List<string>();
        const string query = @"
            SELECT c_time FROM t_appointment
            WHERE  c_date = @date AND c_status != 'Cancelled'
            AND    (c_departmentid = @deptId OR c_patientid = @patientId)";
        try
        {
            if (_conn.State != System.Data.ConnectionState.Open) _conn.Open();
            using var cmd = new NpgsqlCommand(query, _conn);
            cmd.Parameters.AddWithValue("deptId", departmentId);
            cmd.Parameters.AddWithValue("patientId", patientId);
            cmd.Parameters.AddWithValue("date", DateOnly.Parse(date));
            using var r = cmd.ExecuteReader();
            while (r.Read())
                booked.Add(r.GetFieldValue<TimeOnly>(0).ToString("hh:mm tt"));
        }
        catch (Exception ex) { Console.WriteLine("❌ GetBookedSlots: " + ex.Message); }
        finally { if (_conn.State == System.Data.ConnectionState.Open) _conn.Close(); }
        return booked;
    }

    public (bool success, string message) BookAppointment(AppointmentModel model)
    {
        const string pendingCheck = @"
            SELECT COUNT(*) FROM t_appointment
            WHERE c_patientid = @patientId AND c_status = 'Pending'";

        const string slotCheck = @"
            SELECT c_patientid, c_departmentid FROM t_appointment
            WHERE  c_date = @date AND c_time = @time AND c_status != 'Cancelled'
            AND    (c_departmentid = @deptId OR c_patientid = @patientId)";

        const string insertQry = @"
            INSERT INTO t_appointment (c_patientid, c_departmentid, c_date, c_time, c_status)
            VALUES (@patientId, @deptId, @date, @time, 'Pending')
            RETURNING c_appointmentid";

        try
        {
            if (_conn.State != System.Data.ConnectionState.Open) _conn.Open();

            // 1. Pending limit check
            using (var cmd = new NpgsqlCommand(pendingCheck, _conn))
            {
                cmd.Parameters.AddWithValue("patientId", model.c_PatientId);
                if (Convert.ToInt32(cmd.ExecuteScalar()) >= 2)
                    return (false, "You already have 2 pending appointments.");
            }

            var timeValue = TimeOnly.Parse(model.c_Time!);

            // 2. Slot availability check
            using (var cmd = new NpgsqlCommand(slotCheck, _conn))
            {
                cmd.Parameters.AddWithValue("deptId", model.c_DepartmentId);
                cmd.Parameters.AddWithValue("patientId", model.c_PatientId);
                cmd.Parameters.AddWithValue("date", model.c_Date);
                cmd.Parameters.AddWithValue("time", timeValue);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    if (r.GetInt32(0) == model.c_PatientId) return (false, "You already have an appointment at this time.");
                    if (r.GetInt32(1) == model.c_DepartmentId) return (false, "This slot is already booked.");
                }
            }

            // 3. Insert and get the new ID
            using (var cmd = new NpgsqlCommand(insertQry, _conn))
            {
                cmd.Parameters.AddWithValue("patientId", model.c_PatientId);
                cmd.Parameters.AddWithValue("deptId", model.c_DepartmentId);
                cmd.Parameters.AddWithValue("date", model.c_Date);
                cmd.Parameters.AddWithValue("time", timeValue);
                model.c_AppointmentId = Convert.ToInt32(cmd.ExecuteScalar());
            }

            // 4. Fetch patient name, email and department name
            string patientName = "", patientEmail = "", deptName = "";
            const string detailsSql = @"
                SELECT p.c_name, p.c_email, d.c_departname
                FROM   t_patient p, t_department d
                WHERE  p.c_patientid = @patientId AND d.c_departmentid = @deptId";

            using (var cmd = new NpgsqlCommand(detailsSql, _conn))
            {
                cmd.Parameters.AddWithValue("patientId", model.c_PatientId);
                cmd.Parameters.AddWithValue("deptId", model.c_DepartmentId);
                using var r = cmd.ExecuteReader();
                if (r.Read()) { patientName = r.GetString(0); patientEmail = r.GetString(1); deptName = r.GetString(2); }
            }

            // 5. Index FULL document to Elasticsearch
            var esDoc = new
            {
                appointmentId = model.c_AppointmentId.ToString(),
                patientId = model.c_PatientId.ToString(),
                patientName,
                departmentId = model.c_DepartmentId,
                departmentName = deptName,
                appointmentDate = DateTime.SpecifyKind(model.c_Date.Date, DateTimeKind.Utc),
                appointmentTime = timeValue.ToString("hh:mm tt"),
                status = "Pending",
                createdAt = DateTime.UtcNow
            };

            _ = Task.Run(async () =>
            {
                try { await _elasticsearchService.IndexDocumentAsync(esDoc, "clinic_appointments", esDoc.appointmentId); }
                catch (Exception ex) { Console.WriteLine($"⚠️ ES index failed: {ex.Message}"); }
            });

            // 6. Send confirmation email via RabbitMQ
            if (!string.IsNullOrEmpty(patientEmail))
            {
                try
                {
                    string templatePath = Path.Combine(_env.WebRootPath, "templates", "appointment_booked.html");
                    string emailBody = File.ReadAllText(templatePath)
                        .Replace("{{UserName}}", patientName)
                        .Replace("{{Department}}", deptName)
                        .Replace("{{Date}}", model.c_Date.ToString("dd MMM yyyy"))
                        .Replace("{{Time}}", timeValue.ToString("hh:mm tt"))
                        .Replace("{{MyAppointmentsUrl}}", "http://localhost:5125/User/MyAppointments");

                    _rabbitMQService.PublishEmailMessage(new EmailMessage
                    {
                        ToEmail = patientEmail,
                        Subject = "Appointment Booked - MediCare",
                        Body = emailBody,
                        IsHtml = true
                    });
                }
                catch (Exception ex) { Console.WriteLine("❌ Email Notification Error: " + ex.Message); }
            }

            return (true, "Appointment booked successfully.");
        }
        catch (Exception ex) { return (false, ex.Message); }
        finally { if (_conn.State == System.Data.ConnectionState.Open) _conn.Close(); }
    }

    public List<object> GetRecentAppointments(int patientId)
    {
        var list = new List<object>();
        const string query = @"
            SELECT a.c_appointmentid, d.c_departname, a.c_date, a.c_time, a.c_status, a.c_departmentid
            FROM   t_appointment a
            JOIN   t_department d ON a.c_departmentid = d.c_departmentid
            WHERE  a.c_patientid = @patientId
            ORDER  BY a.c_date DESC";
        try
        {
            if (_conn.State != System.Data.ConnectionState.Open) _conn.Open();
            using var cmd = new NpgsqlCommand(query, _conn);
            cmd.Parameters.AddWithValue("@patientId", patientId);
            using var r = cmd.ExecuteReader();
            while (r.Read())
                list.Add(new
                {
                    id = r.GetInt32(0),
                    department = r.GetString(1),
                    date = r.GetDateTime(2).ToString("dd MMM yyyy"),
                    time = r.GetTimeSpan(3).ToString(@"hh\:mm"),
                    status = r.GetString(4),
                    departmentId = r.GetInt32(5)
                });
        }
        finally { if (_conn.State == System.Data.ConnectionState.Open) _conn.Close(); }
        return list;
    }

    // Reschedule:
    public bool RescheduleAppointment(int id, string date, string time)
    {
        const string query = @"
            UPDATE t_appointment SET c_date=@date, c_time=@time, c_status='Pending'
            WHERE  c_appointmentid=@id";
        try
        {
            if (_conn.State != System.Data.ConnectionState.Open) _conn.Open();
            using var cmd = new NpgsqlCommand(query, _conn);
            cmd.Parameters.AddWithValue("@date", DateOnly.Parse(date));
            cmd.Parameters.AddWithValue("@time", TimeOnly.Parse(time));
            cmd.Parameters.AddWithValue("@id", id);
            cmd.ExecuteNonQuery();

            var appointmentDate = DateTime.SpecifyKind(DateOnly.Parse(date).ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
            _ = Task.Run(async () =>
            {
                try
                {
                    await _elasticsearchService.UpdateDocumentAsync(
                        "clinic_appointments", id.ToString(),
                        new { appointmentDate, appointmentTime = time, status = "Pending", updatedAt = DateTime.UtcNow }
                    );
                }
                catch (Exception ex) { Console.WriteLine($"⚠️ ES reschedule update failed: {ex.Message}"); }
            });

            return true;
        }
        catch (Exception ex) { Console.WriteLine("❌ RescheduleAppointment: " + ex.Message); return false; }
        finally { if (_conn.State == System.Data.ConnectionState.Open) _conn.Close(); }
    }

    // Cancel
    public void CancelAppointment(int id)
    {
        const string query = "UPDATE t_appointment SET c_status='Cancelled' WHERE c_appointmentid=@id";
        try
        {
            if (_conn.State != System.Data.ConnectionState.Open) _conn.Open();
            using var cmd = new NpgsqlCommand(query, _conn);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.ExecuteNonQuery();

            _ = Task.Run(async () =>
            {
                try
                {
                    await _elasticsearchService.UpdateDocumentAsync(
                        "clinic_appointments", id.ToString(),
                        new { status = "Cancelled", updatedAt = DateTime.UtcNow }
                    );
                }
                catch (Exception ex) { Console.WriteLine($"⚠️ ES cancel update failed: {ex.Message}"); }
            });
        }
        catch (Exception ex) { Console.WriteLine("❌ CancelAppointment: " + ex.Message); }
        finally { if (_conn.State == System.Data.ConnectionState.Open) _conn.Close(); }
    }
}