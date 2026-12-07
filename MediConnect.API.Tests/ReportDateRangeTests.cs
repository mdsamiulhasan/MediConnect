using MediConnect.API.Services.Reports;
using Xunit;
namespace MediConnect.API.Tests;
public sealed class ReportDateRangeTests
{
    private static readonly DateOnly Today=new(2026,12,7);
    [Theory]
    [InlineData("today",0,0)]
    [InlineData("yesterday",1,1)]
    [InlineData("last7",6,0)]
    [InlineData("last30",29,0)]
    public void ResolvesSupportedPresets(string preset,int daysBefore,int endDaysBefore)
    {
        Assert.True(ReportDateRange.TryResolve(Today,preset,null,null,out var start,out var end));
        Assert.Equal(Today.AddDays(-daysBefore),start); Assert.Equal(Today.AddDays(-endDaysBefore),end);
    }
    [Fact]
    public void RejectsIncompleteOrReversedCustomRange()
    {
        Assert.False(ReportDateRange.TryResolve(Today,"custom",Today.AddDays(-1),null,out _,out _));
        Assert.False(ReportDateRange.TryResolve(Today,"custom",Today,Today.AddDays(-1),out _,out _));
    }
    [Fact]
    public void RejectsUnknownAndExcessiveRanges()
    {
        Assert.False(ReportDateRange.TryResolve(Today,"tomorrow",null,null,out _,out _));
        Assert.False(ReportDateRange.TryResolve(Today,"custom",Today.AddDays(-367),Today,out _,out _));
        Assert.False(ReportDateRange.TryResolve(Today,"last7",Today.AddDays(-6),Today,out _,out _));
    }
    [Fact]
    public void ResolvesMonthPresetsAtCalendarBoundaries()
    {
        Assert.True(ReportDateRange.TryResolve(Today,"thisMonth",null,null,out var thisMonth,out var thisMonthEnd));
        Assert.Equal(new DateOnly(2026,12,1),thisMonth); Assert.Equal(Today,thisMonthEnd);
        Assert.True(ReportDateRange.TryResolve(Today,"previousMonth",null,null,out var prior,out var priorEnd));
        Assert.Equal(new DateOnly(2026,11,1),prior); Assert.Equal(new DateOnly(2026,11,30),priorEnd);
    }
}
