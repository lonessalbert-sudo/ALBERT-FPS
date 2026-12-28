using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace AlbertFpsOptimizer.Views.Controls;

public partial class CyberGrid3DControl : UserControl
{
    private const double CellSpacing = 1.2;
    private Window? _hostWindow;
    private bool _isSubscribed;
    private readonly Stopwatch _timer = new();
    private double _lastSec;

    public double SpeedMultiplier { get; set; } = 1.0;

    public CyberGrid3DControl()
    {
        InitializeComponent();
        GridMeshModel.Geometry = BuildWireframeGridMesh();

        Loaded += (_, _) =>
        {
            AttachWindow();
            EvaluateLoop();
        };
        Unloaded += (_, _) =>
        {
            StopLoop();
            DetachWindow();
        };
        IsVisibleChanged += (_, _) => EvaluateLoop();
    }

    private void AttachWindow()
    {
        DetachWindow();
        _hostWindow = Window.GetWindow(this);
        if (_hostWindow != null)
        {
            _hostWindow.Activated += OnWindowFocusChanged;
            _hostWindow.Deactivated += OnWindowFocusChanged;
            _hostWindow.StateChanged += OnWindowFocusChanged;
        }
    }

    private void DetachWindow()
    {
        if (_hostWindow != null)
        {
            _hostWindow.Activated -= OnWindowFocusChanged;
            _hostWindow.Deactivated -= OnWindowFocusChanged;
            _hostWindow.StateChanged -= OnWindowFocusChanged;
            _hostWindow = null;
        }
    }

    private void OnWindowFocusChanged(object? sender, EventArgs e) => EvaluateLoop();

    private void EvaluateLoop()
    {
        bool active = _hostWindow == null || (_hostWindow.IsActive && _hostWindow.WindowState != WindowState.Minimized);
        if (IsLoaded && IsVisible && active)
        {
            if (!_isSubscribed)
            {
                _timer.Restart();
                _lastSec = 0;
                CompositionTarget.Rendering += OnRenderFrame;
                _isSubscribed = true;
            }
        }
        else
        {
            StopLoop();
        }
    }

    private void StopLoop()
    {
        if (_isSubscribed)
        {
            CompositionTarget.Rendering -= OnRenderFrame;
            _isSubscribed = false;
        }
        _timer.Stop();
    }

    private void OnRenderFrame(object? sender, EventArgs e)
    {
        double now = _timer.Elapsed.TotalSeconds;
        double dt = now - _lastSec;
        if (dt <= 0) return;
        if (dt > 0.1) dt = 0.016;
        _lastSec = now;

        double speed = 0.85 * Math.Clamp(SpeedMultiplier, 0.2, 4.0);
        GridScrollTransform.OffsetZ = (GridScrollTransform.OffsetZ + dt * speed) % CellSpacing;
    }

    private static MeshGeometry3D BuildWireframeGridMesh()
    {
        var mesh = new MeshGeometry3D();
        const double halfWidth = 14.4;
        const double zStart = -18.0;
        const double zEnd = 6.0;
        const double lineHalfWidth = 0.016;

        // Linhas longitudinais (eixo Z)
        for (double x = -halfWidth; x <= halfWidth + 0.01; x += CellSpacing)
        {
            AddRibbon(
                mesh,
                new Point3D(x - lineHalfWidth, 0, zStart),
                new Point3D(x + lineHalfWidth, 0, zStart),
                new Point3D(x + lineHalfWidth, 0, zEnd),
                new Point3D(x - lineHalfWidth, 0, zEnd));
        }

        // Linhas transversais (eixo X)
        for (double z = zStart; z <= zEnd + 0.01; z += CellSpacing)
        {
            AddRibbon(
                mesh,
                new Point3D(-halfWidth, 0, z - lineHalfWidth),
                new Point3D(halfWidth, 0, z - lineHalfWidth),
                new Point3D(halfWidth, 0, z + lineHalfWidth),
                new Point3D(-halfWidth, 0, z + lineHalfWidth));
        }

        mesh.Freeze();
        return mesh;
    }

    private static void AddRibbon(MeshGeometry3D mesh, Point3D p0, Point3D p1, Point3D p2, Point3D p3)
    {
        int i = mesh.Positions.Count;
        Vector3D up = new(0, 1, 0);

        mesh.Positions.Add(p0);
        mesh.Positions.Add(p1);
        mesh.Positions.Add(p2);
        mesh.Positions.Add(p3);

        mesh.Normals.Add(up);
        mesh.Normals.Add(up);
        mesh.Normals.Add(up);
        mesh.Normals.Add(up);

        mesh.TriangleIndices.Add(i);
        mesh.TriangleIndices.Add(i + 1);
        mesh.TriangleIndices.Add(i + 2);
        mesh.TriangleIndices.Add(i);
        mesh.TriangleIndices.Add(i + 2);
        mesh.TriangleIndices.Add(i + 3);
    }
}
