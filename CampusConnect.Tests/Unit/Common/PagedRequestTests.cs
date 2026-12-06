namespace CampusConnect.Tests.Unit.Common;

using CampusConnect.Domain.Common;
using FluentAssertions;
using Xunit;

public class PagedRequestTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(1, 1)]
    [InlineData(7, 7)]
    public void PageNumberSafe_ShouldClampInvalidValues(int input, int expected)
        => new PagedRequest { PageNumber = input }.PageNumberSafe.Should().Be(expected);

    [Theory]
    [InlineData(0, 25)]
    [InlineData(-10, 25)]
    [InlineData(50, 50)]
    [InlineData(5000, 200)]
    public void PageSizeSafe_ShouldClampToAllowedRange(int input, int expected)
        => new PagedRequest { PageSize = input }.PageSizeSafe.Should().Be(expected);

    [Fact]
    public void Skip_ShouldBeCalculatedFromPagedPageAndSize()
    {
        var request = new PagedRequest { PageNumber = 3, PageSize = 20 };

        request.Skip.Should().Be(40);
    }

    [Fact]
    public void Defaults_ShouldBeSafeForDirectUse()
    {
        var request = new PagedRequest();

        request.PageNumber.Should().Be(1);
        request.PageSize.Should().Be(25);
        request.SortDirection.Should().Be(SortDirection.Descending);
    }
}
