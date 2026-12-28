using System.Globalization;
using Attener.Features.Subjects;
using Microsoft.Data.Sqlite;

namespace Attener.Features.Attendance;

public sealed class CalendarStatusRepository
{
    private readonly string _connectionString;

    public CalendarStatusRepository(string databasePath)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            ForeignKeys = true
        }.ToString();
    }

    // One status per date for one subject, used to colour the calendar day.
    // Values are the status words stored in the database: "Present", "Absent", "Cancelled", "Not Marked", "No Class".
    // If the subject has several classes on one day, the most important status wins (see Rank).
    // Classes from today onward have no record yet, so they are read from the timetable as "Not Marked"
    // (one year ahead).
    public Dictionary<DateTime, string> GetStatusesForSubject(long subjectId, SubjectType? classType,
        DateOnly upcomingFrom)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT AttendanceDate, Status
            FROM AttendanceRecords
            WHERE SubjectId = $subjectId
              AND ($classType IS NULL OR ClassType = $classType)
            UNION ALL
            SELECT dates.AttendanceDate, 'Not Marked'
            FROM (
                WITH RECURSIVE days(AttendanceDate) AS (
                    SELECT $upcomingFrom
                    UNION ALL
                    SELECT date(AttendanceDate, '+1 day')
                    FROM days WHERE AttendanceDate < date($upcomingFrom, '+1 year')
                )
                SELECT AttendanceDate FROM days
            ) AS dates
            JOIN WeeklySessions ws
              ON ws.DayOfWeek = CAST(strftime('%w', dates.AttendanceDate) AS INTEGER)
             AND ws.EffectiveFrom <= dates.AttendanceDate
             AND (ws.EffectiveTo IS NULL OR ws.EffectiveTo > dates.AttendanceDate)
            JOIN Subjects s ON s.Id = ws.SubjectId
            WHERE ws.SubjectId = $subjectId
              AND ($classType IS NULL OR ws.ClassType = $classType)
              AND (s.IsArchived = 0 OR (s.ArchivedOn IS NOT NULL AND s.ArchivedOn > dates.AttendanceDate))
              AND NOT EXISTS (
                  SELECT 1 FROM AttendanceRecords a
                  WHERE a.SubjectId = ws.SubjectId AND a.AttendanceDate = dates.AttendanceDate
                    AND a.ClassType = ws.ClassType AND a.ScheduledStart = ws.StartTime AND a.IsManual = 0
              );
            """;
        command.Parameters.AddWithValue("$upcomingFrom",
            upcomingFrom.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$subjectId", subjectId);
        command.Parameters.AddWithValue("$classType", classType is null ? DBNull.Value : classType.Value.ToString());

        var statuses = new Dictionary<DateTime, string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var date = DateTime.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture);
            var status = reader.GetString(1);
            if (!statuses.TryGetValue(date, out var existing) || Rank(status) < Rank(existing))
                statuses[date] = status;
        }
        return statuses;
    }

    // Lower number = wins the day's colour.
    private static int Rank(string status) => status switch
    {
        "Absent" => 0,
        "Not Marked" => 1,
        "Present" => 2,
        "Cancelled" => 3,
        _ => 4
    };
}