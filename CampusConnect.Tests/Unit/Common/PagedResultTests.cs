namespace CampusConnect.Tests.Unit.Common;

using CampusConnect.Domain.Common;
using FluentAssertions;
using Xunit;

public class PagedResultTests
{
    [Fact]
    public void TotalPages_ShouldRoundUp()
    {
        var result = PagedResult<string>.From(new[] { "a" }, totalCount: 51, new PagedRequest { PageSize = 25 });

        result.TotalPages.Should().Be(3);
    }

    [Fact]
    public void HasPrevious_AndHasNext_ShouldReflectPosition()
    {
        var request = new PagedRequest { PageNumber = 2, PageSize = 10 };
        var result = PagedResult<string>.From(new[] { "a" }, totalCount: 25, request);

        result.HasPrevious.Should().BeTrue();
        result.HasNext.Should().BeTrue();
    }

    [Fact]
    public void EmptyResult_ShouldHaveNoPages()
    {
        var result = PagedResult<string>.Empty();

        result.TotalCount.Should().Be(0);
        result.Items.Should().BeEmpty();
        result.TotalPages.Should().Be(0);
        result.HasPrevious.Should().BeFalse();
        result.HasNext.Should().BeFalse();
    }

    [Fact]
    public void From_ShouldNormaliseRequestedPageMetadata()
    {
        var request = new PagedRequest { PageNumber = 0, PageSize = -5 };
        var result = PagedResult<string>.From(new[] { "a" }, totalCount: 1, request);

        result.PageNumber.Should().Be(1);
        result.PageSize.Should().Be(25);
    }
}
