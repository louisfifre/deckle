namespace Deckle.Input;

public sealed record TouchpadCapabilities(
    string DeviceName,
    uint VendorId,
    uint ProductId,
    int XMin,
    int XMax,
    int YMin,
    int YMax,
    int ContactSlots,
    int ReportByteLength)
{
    public int XRange => XMax - XMin;
    public int YRange => YMax - YMin;
}
