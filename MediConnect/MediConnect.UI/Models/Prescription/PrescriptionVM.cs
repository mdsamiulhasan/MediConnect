using System.ComponentModel.DataAnnotations;

namespace MediConnect.UI.Models.Prescription;

public class PrescriptionVM
{
    public long PrescriptionId { get; set; }
    public string PrescriptionNo { get; set; } = string.Empty;
    public int DoctorId { get; set; }
    public string? DoctorName { get; set; }
    public long PatientId { get; set; }
    public string? PatientName { get; set; }
    public long? AppointmentId { get; set; }
    public DateTime PrescriptionDate { get; set; }
    public string? Diagnosis { get; set; }
    public string? Advice { get; set; }
    public DateTime? FollowUpDate { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<PrescriptionDetailVM> Details { get; set; } = new();
}

public class PrescriptionDetailVM
{
    public long PrescriptionDetailId { get; set; }
    public string MedicineName { get; set; } = string.Empty;
    public string? Strength { get; set; }
    public string? Dosage { get; set; }
    public string? Frequency { get; set; }
    public string? Duration { get; set; }
    public string? Instructions { get; set; }
    public int SortOrder { get; set; }
}

public class CreatePrescriptionVM
{
    [Required] public int DoctorId { get; set; }
    [Required] public long PatientId { get; set; }
    public long? AppointmentId { get; set; }
    [DataType(DataType.Date)] public DateTime PrescriptionDate { get; set; } = DateTime.Today;
    [StringLength(1500)] public string? Diagnosis { get; set; }
    public string? Advice { get; set; }
    [DataType(DataType.Date)] public DateTime? FollowUpDate { get; set; }
    public List<CreatePrescriptionDetailVM> Details { get; set; } = Enumerable.Range(0,5).Select(_ => new CreatePrescriptionDetailVM()).ToList();
}

public class CreatePrescriptionDetailVM
{
    [StringLength(200)] public string? MedicineName { get; set; }
    [StringLength(80)] public string? Strength { get; set; }
    [StringLength(100)] public string? Dosage { get; set; }
    [StringLength(100)] public string? Frequency { get; set; }
    [StringLength(100)] public string? Duration { get; set; }
    [StringLength(500)] public string? Instructions { get; set; }
}
