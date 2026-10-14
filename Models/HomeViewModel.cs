namespace CovenantMedia.Models;
public class HomeViewModel { public Service? LiveService { get; set; } public List<Service> Recordings { get; set; } = []; public List<EventAnnouncement> Events { get; set; } = []; public PastorProfile? Pastor { get; set; } }
