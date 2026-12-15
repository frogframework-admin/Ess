namespace EssApp.Controls;

/// <summary>
/// Glyph Material Symbols Rounded (font "MaterialSymbols", lihat Resources/Fonts).
/// Font disubset hanya berisi ikon di bawah ini. Untuk menambah ikon, tambahkan namanya di
/// tools/build_fonts.py lalu buat ulang MaterialSymbolsRounded.ttf.
/// Pemakaian XAML: Text="{x:Static ctl:Icons.Notifications}" Style="{StaticResource IconLabel}"
/// </summary>
public static class Icons
{
    public const string FontFamily = "MaterialSymbols";

    public const string Notifications = "\ue7f4";
    public const string NotificationsOff = "\ue7f6";
    public const string BeachAccess = "\ueb3e";
    public const string ReceiptLong = "\uef6e";
    public const string Payments = "\uef63";
    public const string MoreTime = "\uea5d";
    public const string EditCalendar = "\ue742";
    public const string CalendarMonth = "\uebcc";
    public const string SwapHoriz = "\ue8d4";
    public const string TrackChanges = "\ue8e1";
    public const string Forum = "\ue0bf";
    public const string Groups = "\uf233";
    public const string ChevronRight = "\ue409";
    public const string PhotoCamera = "\ue3b0";
    public const string Image = "\ue251";
    public const string PictureAsPdf = "\ue415";
    public const string Description = "\ue873";
    public const string Warning = "\ue002";
    public const string CheckCircle = "\ue86c";
    public const string Campaign = "\uef49";
    public const string Event = "\ue24f";
    public const string EditNote = "\ue745";
    public const string FactCheck = "\uf0c5";
}
