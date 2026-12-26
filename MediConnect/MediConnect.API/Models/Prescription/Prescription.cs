namespace MediConnect.API.Models.Prescription;

public class Prescription
{
    public long PrescriptionId { get; set; }
    public string PrescriptionNo { get; set; } = string.Empty;
    public int DoctorId { get; set; }
    public string? DoctorName { get; set; }
    public long PatientId { get; set; }
    public string? PatientName { get; set; }
    public long? AppointmentId { get; set; }
    public long? MedicalRecordId { get; set; }
    public DateTime PrescriptionDate { get; set; }
    public string? Diagnosis { get; set; }
    public string? Advice { get; set; }
    public DateTime? FollowUpDate { get; set; }
    public string? PdfStorageKey { get; set; }
    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<PrescriptionDetail> Details { get; set; } = new();
}

public class PrescriptionDetail
{
    public long PrescriptionDetailId { get; set; }
    public long PrescriptionId { get; set; }
    public string MedicineName { get; set; } = string.Empty;
    public string? Strength { get; set; }
    public string? Dosage { get; set; }
    public string? Frequency { get; set; }
    public string? Duration { get; set; }
    public string? Instructions { get; set; }
    public int SortOrder { get; set; }
}
