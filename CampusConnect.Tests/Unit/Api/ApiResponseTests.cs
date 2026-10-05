namespace CampusConnect.Tests.Unit.Api;

using CampusConnect.Domain.Common;
using CampusConnect.Web.Contracts;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc;
using Xunit;

/// <summary>
/// The API response envelope.
/// <para>
/// The contract every client depends on. Each case corresponds to a way a client could be written
/// to work against this API and then silently break: a null <c>success</c>, an empty error list on
/// a failure, or a missing field forcing a null check in client code.
/// </para>
/// </summary>
public class ApiResponseTests
{
    [Fact]
    public void Ok_ShouldAlwaysSetSuccessAndCarryTheData()
    {
        var response = ApiResponse.Ok(new { id = 7 }, "Loaded.");

        response.Success.Should().BeTrue();
        response.Message.Should().Be("Loaded.");
        response.Data.Should().NotBeNull();

        // Empty rather than null: a client iterating errors needs no null check, and the two
        // states would otherwise both have to be handled.
        response.Errors.Should().BeEmpty();
    }

    [Fact]
    public void Fail_ShouldAlwaysSetSuccessFalse()
    {
        var response = ApiResponse.Fail<object>("bad", "It broke.");

        response.Success.Should().BeFalse();
        response.Errors.Should().ContainSingle();
    }

    [Fact]
    public void Fail_WithOneError_ShouldCopyTheErrorMessageIntoTheSummary()
    {
        // A client showing a toast reads `message`; a client rendering a field list reads
        // `errors`. Both must be populated rather than one being left blank.
        var response = ApiResponse.Fail<object>("not_found", "No such student.");

        response.Message.Should().Be("No such student.");
        response.Errors.Single().Message.Should().Be("No such student.");
    }

    [Fact]
    public void Fail_WithNoErrors_ShouldStillProduceAMessage()
    {
        // A failure reporting no message is the worst case: the client shows nothing and the user
        // sees a blank screen.
        var response = ApiResponse.Fail<object>([], message: null);

        response.Success.Should().BeFalse();
        response.Message.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void ApiError_ShouldCarryTheOffendingField()
    {
        var error = new ApiError("validation_error", "Required.", "Email");

        error.Code.Should().Be("validation_error");
        error.Field.Should().Be("Email");
    }

    [Fact]
    public void PagedMeta_ShouldReflectTheServicePage()
    {
        var page = new PagedResult<string>
        {
            Items = ["a", "b"],
            TotalCount = 42,
            PageNumber = 2,
            PageSize = 25
        };

        var meta = new PagedMeta(
            page.PageNumber, page.PageSize, page.TotalCount, page.TotalPages,
            page.HasNext, page.HasPrevious);

        meta.TotalCount.Should().Be(42);
        meta.TotalPages.Should().Be(2);
        meta.HasPrevious.Should().BeTrue();
        meta.HasNext.Should().BeFalse();
    }
}
/// <summary>
/// Model-binding failures must reach the client in the same envelope as everything else.
/// </summary>
public class ApiValidationTests
{
    private static ModelStateDictionary StateWith(params (string Field, string Message)[] failures)
    {
        var state = new ModelStateDictionary();

        foreach (var (field, message) in failures)
        {
            state.AddModelError(field, message);
        }

        return state;
    }

    /// <summary>
    /// ActionContext exposes ModelState as a read-only property backed by its constructor. The
    /// factory under test only reads it, so the state is supplied through the constructor rather
    /// than by mutating an HttpContext feature that a bare DefaultHttpContext does not expose.
    /// </summary>
    private static ActionContext ContextFor(ModelStateDictionary state)
    {
        var routeData = new Microsoft.AspNetCore.Routing.RouteData();
        var actionDescriptor = new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor();

        return new ActionContext(
            new DefaultHttpContext(),
            routeData,
            actionDescriptor,
            state);
    }

    [Fact]
    public void ToErrors_ShouldKeyEachErrorByItsField()
    {
        var errors = ApiValidation.ToErrors(StateWith(
            ("Email", "Enter a valid email address."),
            ("StudentNumber", "Student number is required.")));

        errors.Should().HaveCount(2);
        errors.Should().Contain(e => e.Field == "Email" && e.Message == "Enter a valid email address.");
        errors.Should().Contain(e => e.Field == "StudentNumber");
    }

    [Fact]
    public void ToErrors_ShouldUseAStableCodeForEveryValidationFailure()
    {
        // Clients branch on the code, so it must not vary with the message or the field.
        var errors = ApiValidation.ToErrors(StateWith(
            ("A", "one"), ("B", "two"), ("C", "three")));

        errors.Select(e => e.Code).Should().AllBe("validation_error");
    }

    [Fact]
    public void ToErrors_WithMultipleMessagesOnOneField_ShouldReportEach()
    {
        // A field can fail more than one rule, e.g. too short and not the right format.
        // Collapsing them to one would hide a message the developer needs to see.
        var state = new ModelStateDictionary();
        state.AddModelError("Phone", "Too short.");
        state.AddModelError("Phone", "Not a valid number.");

        ApiValidation.ToErrors(state).Should().HaveCount(2);
    }

    [Fact]
    public void ToErrors_WithAnEmptyState_ShouldReturnNoErrors()
    {
        // The factory substitutes a generic error when this happens, so an empty list here is
        // what lets it detect "nothing usable to report".
        ApiValidation.ToErrors(new ModelStateDictionary()).Should().BeEmpty();
    }

    [Fact]
    public void InvalidModelStateResponseFactory_ShouldProduceA400()
    {
        var factory = ApiValidation.InvalidModelStateResponseFactory();

        var result = factory(ContextFor(StateWith(("Email", "Required."))));

        var objectResult = result.Should().BeOfType<ObjectResult>().Subject;

        objectResult.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
    }

    [Fact]
    public void InvalidModelStateResponseFactory_ShouldReturnTheEnvelopeNotProblemDetails()
    {
        var factory = ApiValidation.InvalidModelStateResponseFactory();

        var result = factory(ContextFor(StateWith(("Email", "Required."))));

        // The whole point of the custom factory: one shape for every response, so a client does
        // not need a second parser for validation failures.
        var objectResult = result.Should().BeOfType<ObjectResult>().Subject;

        objectResult.Value.Should().BeOfType<ApiResponse<object>>();

        var envelope = (ApiResponse<object>)objectResult.Value!;

        envelope.Success.Should().BeFalse();
        envelope.Errors.Should().ContainSingle(e => e.Field == "Email");
    }

    [Fact]
    public void InvalidModelStateResponseFactory_WithNothingToReport_ShouldStillExplainItself()
    {
        var factory = ApiValidation.InvalidModelStateResponseFactory();

        var result = factory(ContextFor(new ModelStateDictionary()));

        var objectResult = result.Should().BeOfType<ObjectResult>().Subject;

        var envelope = (ApiResponse<object>)objectResult.Value!;

        // An empty errors array on a 400 reads as "validation passed but something else failed",
        // which sends a developer looking in the wrong place.
        envelope.Success.Should().BeFalse();
        envelope.Errors.Should().NotBeEmpty();
        envelope.Message.Should().NotBeNullOrWhiteSpace();
    }
}
