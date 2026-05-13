using Npgsql;
using MVC.Models;
using MVC.Services;

namespace MVC.BAL;

public class AdminHelper
{
    private readonly NpgsqlConnection     _conn;
    private readonly ElasticsearchService _elasticsearchService;

    public AdminHelper(NpgsqlConnection conn, ElasticsearchService elasticsearchService)
    {
        _conn                 = conn;
        _elasticsearchService = elasticsearchService;
    }

    // Get dashboard stats, pending list and today's schedule
    public DashboardData GetDashboardData()
    {
        var data = new DashboardData();

        const string statsQuery = @"
            SELECT COUNT(*) AS total,
                   SUM(CASE WHEN LOWER(COALESCE(c_status,'Pending')) = 'confirmed'                     THEN 1 ELSE 0 END),
                   SUM(CASE WHEN LOWER(COALESCE(c_status,'Pending')) = 'pending'                       THEN 1 ELSE 0 END),
                   SUM(CASE WHEN LOWER(COALESCE(c_status,'Pending')) IN ('cancelled','canceled') THEN 1 ELSE 0 END)
            FROM t_appointment";

        const string pendingQuery = @"
            SELECT a.c_appointmentid, p.c_name, d.c_departname, a.c_date, a.c_time,
                   COALESCE(a.c_status,'Pending')
            FROM   t_appointment a
            INNER JOIN t_patient    p ON p.c_patientid    = a.c_patientid
            INNER JOIN t_department d ON d.c_departmentid = a.c_departmentid
            WHERE  LOWER(COALESCE(a.c_status,'Pending')) = 'pending'
            ORDER  BY a.c_date, a.c_time
            LIMIT  10";

        const string todayQuery = @"
            SELECT a.c_appointmentid, p.c_name, d.c_departname, a.c_date, a.c_time,
                   COALESCE(a.c_status,'Pending')
            FROM   t_appointment a
            INNER JOIN t_patient    p ON p.c_patientid    = a.c_patientid
            INNER JOIN t_department d ON d.c_departmentid = a.c_departmentid
            WHERE  a.c_date = @today
            ORDER  BY a.c_time";

        try
        {
            if (_conn.State != System.Data.ConnectionState.Open) _conn.Open();

            using (var cmd = new NpgsqlCommand(statsQuery, _conn))
            using (var r = cmd.ExecuteReader())
            {
                if (r.Read())
                {
                    data.TotalAppointments     = r.IsDBNull(0) ? 0 : r.GetInt32(0);
                    data.ConfirmedAppointments = r.IsDBNull(1) ? 0 : r.GetInt32(1);
                    data.PendingAppointments   = r.IsDBNull(2) ? 0 : r.GetInt32(2);
                    data.CancelledAppointments = r.IsDBNull(3) ? 0 : r.GetInt32(3);
                }
            }

            data.PendingList = new List<object>();
            using (var cmd = new NpgsqlCommand(pendingQuery, _conn))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                    data.PendingList.Add(new
                    {
                        appointmentId   = r.GetInt32(0),
                        patientName     = r.GetString(1),
                        departmentName  = r.GetString(2),
                        appointmentDate = r.GetDateTime(3).ToString("dd MMM yyyy"),
                        appointmentTime = r.GetTimeSpan(4).ToString(@"hh\:mm"),
                        status          = r.GetString(5)
                    });
            }

            var today = DateOnly.FromDateTime(DateTime.Today);
            data.TodaySchedule = new List<object>();
            using (var cmd = new NpgsqlCommand(todayQuery, _conn))
            {
                cmd.Parameters.AddWithValue("today", today);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                    data.TodaySchedule.Add(new
                    {
                        appointmentId   = r.GetInt32(0),
                        patientName     = r.GetString(1),
                        departmentName  = r.GetString(2),
                        appointmentDate = r.GetDateTime(3).ToString("dd MMM yyyy"),
                        appointmentTime = r.GetTimeSpan(4).ToString(@"hh\:mm"),
                        status          = r.GetString(5)
                    });
            }
        }
        catch (Exception ex) { Console.WriteLine("❌ GetDashboardData: " + ex.Message); }
        finally { if (_conn.State == System.Data.ConnectionState.Open) _conn.Close(); }

        return data;
    }

    // Get all appointments — used as ES fallback and initial load
    public List<object> GetAppointments(string? search, int? departmentId, string? status)
    {
        var list         = new List<object>();
        var whereClauses = new List<string>();
        var parameters   = new List<NpgsqlParameter>();

        if (!string.IsNullOrWhiteSpace(search))
        {
            whereClauses.Add("(LOWER(p.c_name) LIKE @search OR LOWER(d.c_departname) LIKE @search OR CAST(a.c_appointmentid AS TEXT) LIKE @searchRaw)");
            parameters.Add(new NpgsqlParameter("search",    $"%{search.Trim().ToLower()}%"));
            parameters.Add(new NpgsqlParameter("searchRaw", $"%{search.Trim()}%"));
        }
        if (departmentId.HasValue)
        {
            whereClauses.Add("a.c_departmentid = @departmentId");
            parameters.Add(new NpgsqlParameter("departmentId", departmentId.Value));
        }
        if (!string.IsNullOrWhiteSpace(status))
        {
            whereClauses.Add("LOWER(COALESCE(a.c_status,'Pending')) = @status");
            parameters.Add(new NpgsqlParameter("status", status.Trim().ToLower()));
        }

        var whereSql = whereClauses.Count > 0 ? $"WHERE {string.Join(" AND ", whereClauses)}" : "";

        var query = $@"
            SELECT a.c_appointmentid, a.c_patientid, p.c_name, d.c_departname,
                   a.c_date, a.c_time, COALESCE(a.c_status,'Pending')
            FROM   t_appointment a
            INNER JOIN t_patient    p ON p.c_patientid    = a.c_patientid
            INNER JOIN t_department d ON d.c_departmentid = a.c_departmentid
            {whereSql}
            ORDER BY a.c_date DESC, a.c_time ASC";

        try
        {
            if (_conn.State != System.Data.ConnectionState.Open) _conn.Open();
            using var cmd = new NpgsqlCommand(query, _conn);
            cmd.Parameters.AddRange(parameters.ToArray());
            using var r = cmd.ExecuteReader();
            while (r.Read())
                list.Add(new
                {
                    appointmentId   = r.GetInt32(0),
                    patientId       = r.GetInt32(1),
                    patientName     = r.GetString(2),
                    departmentName  = r.GetString(3),
                    appointmentDate = r.GetDateTime(4).ToString("dd MMM yyyy"),
                    appointmentTime = r.GetTimeSpan(5).ToString(@"hh\:mm"),
                    status          = r.GetString(6)
                });
        }
        catch (Exception ex) { Console.WriteLine("❌ GetAppointments: " + ex.Message); }
        finally { if (_conn.State == System.Data.ConnectionState.Open) _conn.Close(); }

        return list;
    }

    // Get all patients
    public List<object> GetPatients(string? search)
    {
        var list       = new List<object>();
        var whereSql   = string.Empty;
        var parameters = new List<NpgsqlParameter>();

        if (!string.IsNullOrWhiteSpace(search))
        {
            whereSql = "WHERE LOWER(p.c_name) LIKE @search OR LOWER(COALESCE(p.c_email,'')) LIKE @search OR COALESCE(p.c_mobile,'') LIKE @mobileSearch";
            parameters.Add(new NpgsqlParameter("search",       $"%{search.Trim().ToLower()}%"));
            parameters.Add(new NpgsqlParameter("mobileSearch", $"%{search.Trim()}%"));
        }

        var query = $@"
            SELECT p.c_patientid, p.c_name, p.c_email, p.c_mobile, p.c_gender,
                   COALESCE(c.c_cityname,''), COALESCE(s.c_statename,''),
                   COUNT(a.c_appointmentid)
            FROM   t_patient p
            LEFT JOIN t_city        c ON c.c_cityid   = p.c_cityid
            LEFT JOIN t_state       s ON s.c_stateid  = p.c_stateid
            LEFT JOIN t_appointment a ON a.c_patientid = p.c_patientid
            {whereSql}
            GROUP  BY p.c_patientid, p.c_name, p.c_email, p.c_mobile, p.c_gender,
                      c.c_cityname, s.c_statename
            ORDER  BY p.c_name";

        try
        {
            if (_conn.State != System.Data.ConnectionState.Open) _conn.Open();
            using var cmd = new NpgsqlCommand(query, _conn);
            cmd.Parameters.AddRange(parameters.ToArray());
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var city     = r.GetString(5);
                var state    = r.GetString(6);
                var location = string.IsNullOrWhiteSpace(city)
                    ? state
                    : string.IsNullOrWhiteSpace(state) ? city : $"{city}, {state}";

                list.Add(new
                {
                    patientId         = r.GetInt32(0),
                    name              = r.GetString(1),
                    email             = r.IsDBNull(2) ? null : r.GetString(2),
                    mobile            = r.IsDBNull(3) ? null : r.GetString(3),
                    gender            = r.IsDBNull(4) ? null : r.GetString(4),
                    location,
                    totalAppointments = r.GetInt32(7)
                });
            }
        }
        catch (Exception ex) { Console.WriteLine("❌ GetPatients: " + ex.Message); }
        finally { if (_conn.State == System.Data.ConnectionState.Open) _conn.Close(); }

        return list;
    }

    public List<DepartmentModel> GetDepartments()
    {
        var list = new List<DepartmentModel>();
        try
        {
            if (_conn.State != System.Data.ConnectionState.Open) _conn.Open();
            using var cmd = new NpgsqlCommand("SELECT c_departmentid, c_departname FROM t_department ORDER BY c_departname", _conn);
            using var r   = cmd.ExecuteReader();
            while (r.Read())
                list.Add(new DepartmentModel { c_DepartmentId = r.GetInt32(0), c_DepartmentName = r.GetString(1) });
        }
        catch (Exception ex) { Console.WriteLine("❌ GetDepartments: " + ex.Message); }
        finally { if (_conn.State == System.Data.ConnectionState.Open) _conn.Close(); }
        return list;
    }

    // Update appointment status in DB
    public bool UpdateAppointmentStatus(int appointmentId, string status)
    {
        var normalized = status.Trim();
        if (string.IsNullOrWhiteSpace(normalized)) return false;

        const string query = "UPDATE t_appointment SET c_status = @status WHERE c_appointmentid = @id";

        try
        {
            if (_conn.State != System.Data.ConnectionState.Open) _conn.Open();
            using var cmd = new NpgsqlCommand(query, _conn);
            cmd.Parameters.AddWithValue("status", normalized);
            cmd.Parameters.AddWithValue("id",     appointmentId);

            int affected = cmd.ExecuteNonQuery();
            if (affected > 0) IndexStatusUpdateAsync(appointmentId, normalized);
            return affected > 0;
        }
        catch (Exception ex) { Console.WriteLine("❌ UpdateAppointmentStatus: " + ex.Message); return false; }
        finally { if (_conn.State == System.Data.ConnectionState.Open) _conn.Close(); }
    }

    // Sync: Reset indices then reindex all patients and appointments from DB
    public async Task SyncDatabaseToElasticsearch()
    {
        await _elasticsearchService.ResetIndicesAsync();

        if (_conn.State != System.Data.ConnectionState.Open) _conn.Open();

        try
        {
            // 1. Patients
            using (var cmd = new NpgsqlCommand("SELECT c_patientid, c_name, c_email, c_mobile, c_gender FROM t_patient", _conn))
            using (var r   = await cmd.ExecuteReaderAsync())
            {
                while (await r.ReadAsync())
                {
                    var doc = new
                    {
                        patientId = r.GetInt32(0).ToString(),
                        name      = r.IsDBNull(1) ? "" : r.GetString(1),
                        email     = r.IsDBNull(2) ? "" : r.GetString(2),
                        mobile    = r.IsDBNull(3) ? "" : r.GetString(3),
                        gender    = r.IsDBNull(4) ? "" : r.GetString(4),
                        createdAt = DateTime.UtcNow
                    };
                    await _elasticsearchService.IndexDocumentAsync(doc, "clinic_patients", doc.patientId);
                }
            }

            // 2. Appointments — include patientName and departmentName
            const string apptSql = @"
                SELECT a.c_appointmentid, a.c_patientid, p.c_name, d.c_departname,
                       a.c_date, a.c_time, COALESCE(a.c_status,'Pending'), a.c_departmentid
                FROM   t_appointment a
                INNER JOIN t_patient    p ON p.c_patientid    = a.c_patientid
                INNER JOIN t_department d ON d.c_departmentid = a.c_departmentid";

            using (var cmd = new NpgsqlCommand(apptSql, _conn))
            using (var r   = await cmd.ExecuteReaderAsync())
            {
                while (await r.ReadAsync())
                {
                    var doc = new
                    {
                        appointmentId   = r.GetInt32(0).ToString(),
                        patientId       = r.GetInt32(1).ToString(),
                        patientName     = r.GetString(2),
                        departmentName  = r.GetString(3),
                        appointmentDate = DateTime.SpecifyKind(r.GetDateTime(4), DateTimeKind.Utc),
                        appointmentTime = r.GetTimeSpan(5).ToString(@"hh\:mm"),
                        status          = r.GetString(6),
                        departmentId    = r.GetInt32(7),
                        createdAt       = DateTime.UtcNow
                    };
                    await _elasticsearchService.IndexDocumentAsync(doc, "clinic_appointments", doc.appointmentId);
                }
            }
        }
        finally { if (_conn.State == System.Data.ConnectionState.Open) _conn.Close(); }
    }

    public object GetLatestRecordIds()
    {
        int latestAppointmentId = 0, latestPatientId = 0;
        try
        {
            if (_conn.State != System.Data.ConnectionState.Open) _conn.Open();
            using (var cmd = new NpgsqlCommand("SELECT COALESCE(MAX(c_appointmentid),0) FROM t_appointment", _conn))
                latestAppointmentId = Convert.ToInt32(cmd.ExecuteScalar());
            using (var cmd = new NpgsqlCommand("SELECT COALESCE(MAX(c_patientid),0) FROM t_patient", _conn))
                latestPatientId = Convert.ToInt32(cmd.ExecuteScalar());
        }
        catch (Exception ex) { Console.WriteLine("❌ GetLatestRecordIds: " + ex.Message); }
        finally { if (_conn.State == System.Data.ConnectionState.Open) _conn.Close(); }
        return new { latestAppointmentId, latestPatientId };
    }

    // Patch only status + updatedAt
    private void IndexStatusUpdateAsync(int appointmentId, string status)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await _elasticsearchService.UpdateDocumentAsync(
                    "clinic_appointments",
                    appointmentId.ToString(),
                    new { status, updatedAt = DateTime.UtcNow }
                );
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️ ES status-update failed ({appointmentId}): {ex.Message}");
            }
        });
    }
}

public class DashboardData
{
    public int          TotalAppointments     { get; set; }
    public int          ConfirmedAppointments { get; set; }
    public int          PendingAppointments   { get; set; }
    public int          CancelledAppointments { get; set; }
    public List<object> PendingList           { get; set; } = new();
    public List<object> TodaySchedule         { get; set; } = new();
}