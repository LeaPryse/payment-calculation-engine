namespace PaymentEngine.Domain;

public sealed record MonthSlice(DateOnly From, DateOnly To)
{
    public int Year => From.Year;
    public int Month => From.Month;
    public int DaysInMonth => DateTime.DaysInMonth(Year, Month);
    public int CoveredDays => To.DayNumber - From.DayNumber + 1;
    public bool IsFullMonth => CoveredDays == DaysInMonth;
    public string Key => $"{Year:D4}-{Month:D2}";
}
