namespace CampusConnect.Web.ViewModels.Exams;

using CampusConnect.Application.DTOs.Exams;
using CampusConnect.Application.Interfaces.Repositories;

/// <summary>The exam form plus the pickers it needs, loaded in one round trip.</summary>
public sealed class ExamFormViewModel
{
    public ExamFormDto Form { get; set; } = new();

    public ExamOptionSet Options { get; set; } = new([], [], []);
}