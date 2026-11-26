namespace CovenantMedia.Models;

/// <summary>One series on the series index: what it is and how much of it is published.</summary>
public sealed record SeriesSummary(int Id, string Title, string? Description, int Count, DateTime? LatestUtc);

/// <summary>One series with its published messages, newest first.</summary>
public sealed record SeriesPage(Series Series, List<Service> Messages);
