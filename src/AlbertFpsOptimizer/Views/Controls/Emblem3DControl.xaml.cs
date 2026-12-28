using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace AlbertFpsOptimizer.Views.Controls;

public partial class Emblem3DControl : UserControl
{
    private Window? _hostWindow;
    private bool _isRenderingSubscribed;
    private readonly Stopwatch _frameTimer = new();
    private double _lastSeconds;

    public bool IsAnimationPaused { get; private set; } = true;
    public double SpeedMultiplier { get; set; } = 1.0;
    public event Action<bool>? PauseStateChanged;

    public Emblem3DControl()
    {
        InitializeComponent();

        CoreCrystalModel.Geometry = BuildFacetedOctahedronMesh(radius: 0.78, height: 1.06);
        OuterShieldRingModel.Geometry = BuildOctagonalRingMesh(innerRadius: 1.16, outerRadius: 1.42, halfThickness: 0.13, segments: 8);

        Loaded += OnControlLoaded;
        Unloaded += OnControlUnloaded;
        IsVisibleChanged += OnIsVisibleChanged;
    }

    private void OnControlLoaded(object sender, RoutedEventArgs e)
    {
        AttachHostWindowEvents();
        EvaluateAnimationState();
    }

    private void OnControlUnloaded(object sender, RoutedEventArgs e)
    {
        StopRenderingLoop();
        DetachHostWindowEvents();
    }

    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        EvaluateAnimationState();
    }

    private void AttachHostWindowEvents()
    {
        DetachHostWindowEvents();
        _hostWindow = Window.GetWindow(this);
        if (_hostWindow != null)
        {
            _hostWindow.Activated += OnHostWindowStateOrFocusChanged;
            _hostWindow.Deactivated += OnHostWindowStateOrFocusChanged;
            _hostWindow.StateChanged += OnHostWindowStateOrFocusChanged;
        }
    }

    private void DetachHostWindowEvents()
    {
        if (_hostWindow != null)
        {
            _hostWindow.Activated -= OnHostWindowStateOrFocusChanged;
            _hostWindow.Deactivated -= OnHostWindowStateOrFocusChanged;
            _hostWindow.StateChanged -= OnHostWindowStateOrFocusChanged;
            _hostWindow = null;
        }
    }

    private void OnHostWindowStateOrFocusChanged(object? sender, EventArgs e)
    {
        EvaluateAnimationState();
    }

    private void EvaluateAnimationState()
    {
        bool windowActive = _hostWindow == null || (_hostWindow.IsActive && _hostWindow.WindowState != WindowState.Minimized);
        bool shouldAnimate = IsLoaded && IsVisible && windowActive;

        if (shouldAnimate)
        {
            StartRenderingLoop();
        }
        else
        {
            // Pausa 100% do loop 3D ao perder foco ou minimizar (0.0% de CPU/GPU durante o jogo)
            StopRenderingLoop();
        }
    }

    private void StartRenderingLoop()
    {
        if (_isRenderingSubscribed) return;

        _frameTimer.Restart();
        _lastSeconds = 0;
        CompositionTarget.Rendering += OnCompositionTargetRendering;
        _isRenderingSubscribed = true;

        if (IsAnimationPaused)
        {
            IsAnimationPaused = false;
            PauseStateChanged?.Invoke(false);
        }
    }

    private void StopRenderingLoop()
    {
        if (_isRenderingSubscribed)
        {
            CompositionTarget.Rendering -= OnCompositionTargetRendering;
            _isRenderingSubscribed = false;
        }

        _frameTimer.Stop();

        if (!IsAnimationPaused)
        {
            IsAnimationPaused = true;
            PauseStateChanged?.Invoke(true);
        }
    }

    private void OnCompositionTargetRendering(object? sender, EventArgs e)
    {
        double now = _frameTimer.Elapsed.TotalSeconds;
        double dt = now - _lastSeconds;
        if (dt <= 0) return;

        // Limita delta para saltos suaves após retomada de foco
        if (dt > 0.1) dt = 0.016;
        _lastSeconds = now;

        double mult = Math.Clamp(SpeedMultiplier, 0.2, 5.0);
        CoreRotationY.Angle = (CoreRotationY.Angle + dt * 44.0 * mult) % 360.0;
        RingRotation.Angle = (RingRotation.Angle - dt * 28.0 * mult + 360.0) % 360.0;
    }

    private static MeshGeometry3D BuildFacetedOctahedronMesh(double radius, double height)
    {
        var mesh = new MeshGeometry3D();

        Point3D top = new(0, height, 0);
        Point3D bottom = new(0, -height, 0);
        Point3D front = new(0, 0, radius);
        Point3D right = new(radius, 0, 0);
        Point3D back = new(0, 0, -radius);
        Point3D left = new(-radius, 0, 0);

        // Faces superiores (não-indexadas para reflexos facetados nítidos)
        AddFlatTriangle(mesh, top, front, right);
        AddFlatTriangle(mesh, top, right, back);
        AddFlatTriangle(mesh, top, back, left);
        AddFlatTriangle(mesh, top, left, front);

        // Faces inferiores
        AddFlatTriangle(mesh, bottom, right, front);
        AddFlatTriangle(mesh, bottom, back, right);
        AddFlatTriangle(mesh, bottom, left, back);
        AddFlatTriangle(mesh, bottom, front, left);

        mesh.Freeze();
        return mesh;
    }

    private static MeshGeometry3D BuildOctagonalRingMesh(double innerRadius, double outerRadius, double halfThickness, int segments)
    {
        var mesh = new MeshGeometry3D();

        for (int i = 0; i < segments; i++)
        {
            double a0 = (2.0 * Math.PI * i) / segments;
            double a1 = (2.0 * Math.PI * (i + 1)) / segments;

            double cos0 = Math.Cos(a0), sin0 = Math.Sin(a0);
            double cos1 = Math.Cos(a1), sin1 = Math.Sin(a1);

            Point3D inFront0 = new(innerRadius * cos0, innerRadius * sin0, halfThickness);
            Point3D outFront0 = new(outerRadius * cos0, outerRadius * sin0, halfThickness);
            Point3D inFront1 = new(innerRadius * cos1, innerRadius * sin1, halfThickness);
            Point3D outFront1 = new(outerRadius * cos1, outerRadius * sin1, halfThickness);

            Point3D inBack0 = new(innerRadius * cos0, innerRadius * sin0, -halfThickness);
            Point3D outBack0 = new(outerRadius * cos0, outerRadius * sin0, -halfThickness);
            Point3D inBack1 = new(innerRadius * cos1, innerRadius * sin1, -halfThickness);
            Point3D outBack1 = new(outerRadius * cos1, outerRadius * sin1, -halfThickness);

            // Face frontal
            AddFlatQuad(mesh, inFront0, outFront0, outFront1, inFront1);
            // Face traseira
            AddFlatQuad(mesh, outBack0, inBack0, inBack1, outBack1);
            // Borda externa
            AddFlatQuad(mesh, outFront0, outBack0, outBack1, outFront1);
            // Borda interna
            AddFlatQuad(mesh, inBack0, inFront0, inFront1, inBack1);
        }

        mesh.Freeze();
        return mesh;
    }

    private static void AddFlatQuad(MeshGeometry3D mesh, Point3D p0, Point3D p1, Point3D p2, Point3D p3)
    {
        AddFlatTriangle(mesh, p0, p1, p2);
        AddFlatTriangle(mesh, p0, p2, p3);
    }

    private static void AddFlatTriangle(MeshGeometry3D mesh, Point3D p0, Point3D p1, Point3D p2)
    {
        Vector3D normal = Vector3D.CrossProduct(p1 - p0, p2 - p0);
        if (normal.LengthSquared > 1e-9)
        {
            normal.Normalize();
        }

        int baseIndex = mesh.Positions.Count;
        mesh.Positions.Add(p0);
        mesh.Positions.Add(p1);
        mesh.Positions.Add(p2);

        mesh.Normals.Add(normal);
        mesh.Normals.Add(normal);
        mesh.Normals.Add(normal);

        mesh.TriangleIndices.Add(baseIndex);
        mesh.TriangleIndices.Add(baseIndex + 1);
        mesh.TriangleIndices.Add(baseIndex + 2);
    }
}
