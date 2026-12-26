using MediConnect.API.Data;
using Microsoft.Data.SqlClient;
using PrescriptionModel = MediConnect.API.Models.Prescription.Prescription;
using PrescriptionDetailModel = MediConnect.API.Models.Prescription.PrescriptionDetail;

namespace MediConnect.API.Repositories.Prescription;

public class PrescriptionRepository
{
    private readonly DbConnectionFactory _factory;
    public PrescriptionRepository(DbConnectionFactory factory) { _factory = factory; }

    public async Task<List<PrescriptionModel>> GetAllAsync(int? doctorUserId = null, int? patientUserId = null)
    {
        var list = new List<PrescriptionModel>();
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        var sql = @"
SELECT p.PrescriptionId,p.PrescriptionNo,p.DoctorId,dp.FullName AS DoctorName,p.PatientId,pt.PatientName,
       p.AppointmentId,p.MedicalRecordId,p.PrescriptionDate,p.Diagnosis,p.Advice,p.FollowUpDate,
       p.PdfStorageKey,p.CreatedBy,p.CreatedAt
FROM dbo.Prescriptions p
JOIN dbo.DoctorProfiles dp ON dp.DoctorId = p.DoctorId
JOIN dbo.Patients pt ON pt.PatientId = p.PatientId
WHERE (@DoctorUserId IS NULL OR dp.UserId = @DoctorUserId)
  AND (@PatientUserId IS NULL OR pt.UserId = @PatientUserId)
ORDER BY p.PrescriptionDate DESC, p.PrescriptionId DESC";
        using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@DoctorUserId", (object?)doctorUserId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@PatientUserId", (object?)patientUserId ?? DBNull.Value);
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync()) list.Add(Map(reader));
        return list;
    }

    public async Task<PrescriptionModel?> GetByIdAsync(long id)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using (var cmd = new SqlCommand(@"
SELECT p.PrescriptionId,p.PrescriptionNo,p.DoctorId,dp.FullName AS DoctorName,p.PatientId,pt.PatientName,
       p.AppointmentId,p.MedicalRecordId,p.PrescriptionDate,p.Diagnosis,p.Advice,p.FollowUpDate,
       p.PdfStorageKey,p.CreatedBy,p.CreatedAt
FROM dbo.Prescriptions p
JOIN dbo.DoctorProfiles dp ON dp.DoctorId = p.DoctorId
JOIN dbo.Patients pt ON pt.PatientId = p.PatientId
WHERE p.PrescriptionId=@Id", conn))
        {
            cmd.Parameters.AddWithValue("@Id", id);
            using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) return null;
            var p = Map(reader);
            reader.Close();
            p.Details = await GetDetailsAsync(conn, id);
            return p;
        }
    }

    private static async Task<List<PrescriptionDetailModel>> GetDetailsAsync(SqlConnection conn, long prescriptionId)
    {
        var list = new List<PrescriptionDetailModel>();
        using var cmd = new SqlCommand(@"
SELECT PrescriptionDetailId,PrescriptionId,MedicineName,Strength,Dosage,Frequency,Duration,Instructions,SortOrder
FROM dbo.PrescriptionDetails WHERE PrescriptionId=@Id ORDER BY SortOrder, PrescriptionDetailId", conn);
        cmd.Parameters.AddWithValue("@Id", prescriptionId);
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new PrescriptionDetailModel
            {
                PrescriptionDetailId = reader.GetInt64(reader.GetOrdinal("PrescriptionDetailId")),
                PrescriptionId = reader.GetInt64(reader.GetOrdinal("PrescriptionId")),
                MedicineName = reader.GetString(reader.GetOrdinal("MedicineName")),
                Strength = reader.IsDBNull(reader.GetOrdinal("Strength")) ? null : reader.GetString(reader.GetOrdinal("Strength")),
                Dosage = reader.IsDBNull(reader.GetOrdinal("Dosage")) ? null : reader.GetString(reader.GetOrdinal("Dosage")),
                Frequency = reader.IsDBNull(reader.GetOrdinal("Frequency")) ? null : reader.GetString(reader.GetOrdinal("Frequency")),
                Duration = reader.IsDBNull(reader.GetOrdinal("Duration")) ? null : reader.GetString(reader.GetOrdinal("Duration")),
                Instructions = reader.IsDBNull(reader.GetOrdinal("Instructions")) ? null : reader.GetString(reader.GetOrdinal("Instructions")),
                SortOrder = reader.GetInt32(reader.GetOrdinal("SortOrder"))
            });
        }
        return list;
    }

    public async Task<long> CreateAsync(PrescriptionModel p)
    {
        using var conn = _factory.GetConnection();
        await conn.OpenAsync();
        using var tx = (SqlTransaction)await conn.BeginTransactionAsync();
        try
        {
            long id;
            using (var cmd = new SqlCommand(@"
INSERT INTO dbo.Prescriptions (PrescriptionNo,DoctorId,PatientId,AppointmentId,MedicalRecordId,PrescriptionDate,Diagnosis,Advice,FollowUpDate,PdfStorageKey,CreatedBy,CreatedAt)
OUTPUT INSERTED.PrescriptionId
VALUES (@No,@DoctorId,@PatientId,@AppointmentId,@MedicalRecordId,@Date,@Diagnosis,@Advice,@FollowUpDate,NULL,@CreatedBy,SYSUTCDATETIME())", conn, tx))
            {
                cmd.Parameters.AddWithValue("@No", p.PrescriptionNo);
                cmd.Parameters.AddWithValue("@DoctorId", p.DoctorId);
                cmd.Parameters.AddWithValue("@PatientId", p.PatientId);
                cmd.Parameters.AddWithValue("@AppointmentId", (object?)p.AppointmentId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@MedicalRecordId", (object?)p.MedicalRecordId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Date", p.PrescriptionDate);
                cmd.Parameters.AddWithValue("@Diagnosis", (object?)p.Diagnosis ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Advice", (object?)p.Advice ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@FollowUpDate", (object?)p.FollowUpDate ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@CreatedBy", p.CreatedBy);
                id = Convert.ToInt64(await cmd.ExecuteScalarAsync());
            }
            var order = 0;
            foreach (var d in p.Details)
            {
                using var cmd = new SqlCommand(@"
INSERT INTO dbo.PrescriptionDetails (PrescriptionId,MedicineName,Strength,Dosage,Frequency,Duration,Instructions,SortOrder)
VALUES (@PrescriptionId,@MedicineName,@Strength,@Dosage,@Frequency,@Duration,@Instructions,@SortOrder)", conn, tx);
                cmd.Parameters.AddWithValue("@PrescriptionId", id);
                cmd.Parameters.AddWithValue("@MedicineName", d.MedicineName);
                cmd.Parameters.AddWithValue("@Strength", (object?)d.Strength ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Dosage", (object?)d.Dosage ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Frequency", (object?)d.Frequency ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Duration", (object?)d.Duration ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Instructions", (object?)d.Instructions ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@SortOrder", d.SortOrder == 0 ? order : d.SortOrder);
                await cmd.ExecuteNonQueryAsync();
                order++;
            }
            await tx.CommitAsync();
            return id;
        }
        catch { await tx.RollbackAsync(); throw; }
    }

    private static PrescriptionModel Map(SqlDataReader reader) => new()
    {
        PrescriptionId = reader.GetInt64(reader.GetOrdinal("PrescriptionId")),
        PrescriptionNo = reader.GetString(reader.GetOrdinal("PrescriptionNo")),
        DoctorId = reader.GetInt32(reader.GetOrdinal("DoctorId")),
        DoctorName = reader.IsDBNull(reader.GetOrdinal("DoctorName")) ? null : reader.GetString(reader.GetOrdinal("DoctorName")),
        PatientId = reader.GetInt64(reader.GetOrdinal("PatientId")),
        PatientName = reader.IsDBNull(reader.GetOrdinal("PatientName")) ? null : reader.GetString(reader.GetOrdinal("PatientName")),
        AppointmentId = reader.IsDBNull(reader.GetOrdinal("AppointmentId")) ? null : reader.GetInt64(reader.GetOrdinal("AppointmentId")),
        MedicalRecordId = reader.IsDBNull(reader.GetOrdinal("MedicalRecordId")) ? null : reader.GetInt64(reader.GetOrdinal("MedicalRecordId")),
        PrescriptionDate = reader.GetDateTime(reader.GetOrdinal("PrescriptionDate")),
        Diagnosis = reader.IsDBNull(reader.GetOrdinal("Diagnosis")) ? null : reader.GetString(reader.GetOrdinal("Diagnosis")),
        Advice = reader.IsDBNull(reader.GetOrdinal("Advice")) ? null : reader.GetString(reader.GetOrdinal("Advice")),
        FollowUpDate = reader.IsDBNull(reader.GetOrdinal("FollowUpDate")) ? null : reader.GetDateTime(reader.GetOrdinal("FollowUpDate")),
        PdfStorageKey = reader.IsDBNull(reader.GetOrdinal("PdfStorageKey")) ? null : reader.GetString(reader.GetOrdinal("PdfStorageKey")),
        CreatedBy = reader.GetInt32(reader.GetOrdinal("CreatedBy")),
        CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt"))
    };
}
