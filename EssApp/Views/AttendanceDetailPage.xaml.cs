using System.Globalization;
using EssApp.Models;
using EssApp.ViewModels;

namespace EssApp.Views;

public partial class AttendanceDetailPage : ContentPage
{
    private readonly AttendanceDetailViewModel _vm;
    private string? _lastMapKey;

    public AttendanceDetailPage(AttendanceDetailViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _vm.MapTargetChanged -= UpdateMap;
        _vm.MapTargetChanged += UpdateMap;
        UpdateMap(_vm.SelectedPunch);
    }

    protected override void OnDisappearing()
    {
        _vm.MapTargetChanged -= UpdateMap;
        base.OnDisappearing();
    }

    private void UpdateMap(AttendancePunchLog? punch)
    {
        if (punch is null || !punch.HasCoordinates)
            return;

        var lat = punch.Latitude!.Value.ToString(CultureInfo.InvariantCulture);
        var lon = punch.Longitude!.Value.ToString(CultureInfo.InvariantCulture);
        var key = $"{lat},{lon}";
        if (key == _lastMapKey)
            return;
        _lastMapKey = key;

        var html = $$"""
            <!DOCTYPE html>
            <html>
            <head>
              <meta name="viewport" content="width=device-width, initial-scale=1.0, maximum-scale=1.0, user-scalable=no" />
              <link rel="stylesheet" href="https://unpkg.com/leaflet@1.9.4/dist/leaflet.css" />
              <script src="https://unpkg.com/leaflet@1.9.4/dist/leaflet.js"></script>
              <style>
                html, body, #map { margin: 0; padding: 0; width: 100%; height: 100%; background: #eef2f6; }
                .leaflet-control-attribution { font-size: 9px !important; opacity: 0.7; }
              </style>
            </head>
            <body>
              <div id="map"></div>
              <script>
                var map = L.map('map', { zoomControl: false, dragging: true, scrollWheelZoom: false }).setView([{{lat}}, {{lon}}], 17);
                L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
                  maxZoom: 19,
                  attribution: '&copy; OpenStreetMap contributors'
                }).addTo(map);
                L.circle([{{lat}}, {{lon}}], {
                  radius: 18,
                  color: '#1E40AF',
                  fillColor: '#3B82F6',
                  fillOpacity: 0.18,
                  weight: 1.5
                }).addTo(map);
              </script>
            </body>
            </html>
            """;

        MapWebView.Source = new HtmlWebViewSource { Html = html };
    }
}
