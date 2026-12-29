using Simulant.Core;
using Simulant.Core.Environment;
using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Simulant.UI
{
    internal sealed partial class EnvironmentEditorForm
    {
        private readonly DataGridViewEx _collisions = ConfigureGrid(new DataGridViewEx(), 1.8);
        private readonly LabelEx _collisionStatus = MakeLabel("Click Scan. Double-click a row to turn its collision on or off.", LabelTone.Muted);
        private readonly ButtonEx _collisionScan = new ButtonEx
        {
            Text = "Scan", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        private readonly CollisionInspector _collisionInspector;
        private readonly CancellationTokenSource _collisionLifetime = new CancellationTokenSource();
        private readonly TabPageEx _collisionTab;

        private int? _collisionGeneration;

        private TabPageEx BuildCollisionTab()
        {
            _collisions.ScrollBars = ScrollBars.Both;
            _collisions.Columns.Add(MakeColumn("State"));
            _collisions.Columns.Add(MakeColumn("Distance (yalms)"));
            _collisions.Columns.Add(MakeColumn("Collision type"));
            _collisions.Columns.Add(MakeColumn("Material"));
            _collisions.Columns.Add(MakeColumn("Layout ID"));
            _collisions.Columns.Add(MakeColumn("Layout type"));
            _collisions.Columns.Add(MakeColumn("Layer"));
            _collisions.Columns.Add(MakeColumn("Resource path", DataGridViewAutoSizeColumnMode.Fill));
            _collisionScan.Click += (_, __) => ScanCollisions();
            _collisions.CellDoubleClick += (_, e) => ToggleCollision(e.RowIndex);

            var tab = new TabPageEx { Text = "Colliders", Padding = new Padding(14) };
            var layout = MakeRows();
            var warning = MakeLabel("Turning colliders off lets you walk through walls. Be careful.", LabelTone.Small);
            warning.ForeColor = WorkbenchTheme.Yellow;
            warning.AutoEllipsis = false;
            warning.AutoSize = true;
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(warning, 0, 0);
            layout.Controls.Add(MakeBar(_collisionStatus, _collisionScan), 0, 1);
            layout.Controls.Add(_collisions, 0, 2);
            tab.Controls.Add(layout);
            return tab;
        }

        private async void ScanCollisions()
        {
            if (!_host.Configuration.DeveloperMode)
            {
                return;
            }

            _collisions.Rows.Clear();
            _collisionScan.Enabled = false;
            _collisionStatus.Text = "Scanning colliders…";
            _collisionGeneration = null;
            try
            {
                var environment = _host.EnvironmentService;
                if (environment == null || !environment.TryReadCurrent(out var shown))
                    throw new InvalidOperationException("Wait for the zone to finish loading.");

                var generation = _host.WorldGeneration;
                var cancellation = _collisionLifetime.Token;
                var (hits, groundHit, points) = await Task.Run(() => _collisionInspector.Scan(shown, generation), cancellation);
                if (IsDisposed || Disposing || !_host.Configuration.DeveloperMode)
                    return;
                if (generation != _host.WorldGeneration ||
                    !environment.TryReadCurrent(out var current) || !shown.IsSameRegion(current))
                    throw new InvalidOperationException("The zone has changed. Scan again.");

                foreach (var hit in hits)
                {
                    var id = hit.LayoutId == 0 ? "—" : $"0x{unchecked((uint)hit.LayoutId):X8}";
                    if (hit.LayoutId >> 32 != 0)
                        id += $"/{hit.LayoutId >> 32:X8}";
                    var index = _collisions.Rows.Add(null, hit.Distance.ToString("0.00"), hit.ColliderType, $"0x{hit.Material:X}", id,
                        hit.InstanceType ?? "—", hit.LayerId?.ToString() ?? "—", hit.Path ?? "—");
                    var row = _collisions.Rows[index];
                    row.Tag = hit;
                    UpdateCollisionRow(row, hit.Enabled);
                }
                _collisionGeneration = generation;
                var ground = groundHit ? "Ground under you found" : "No ground under you";
                var enabledCount = Array.FindAll(hits, hit => hit.Enabled).Length;
                _collisionStatus.Text = enabledCount == 0 ? $"{ground}, nothing within {CollisionInspector.Range:0} yalms around you." :
                    $"{ground}, {enabledCount} colliders around you. Double-click a row to switch it.";
                if (points.Length != 0)
                {
                    await Task.Run(() => MarkCollisionPoints(points, generation, cancellation), cancellation);
                }
            }
            catch (OperationCanceledException) when (_collisionLifetime.IsCancellationRequested)
            {
            }
            catch (Exception error)
            {
                if (!IsDisposed && !Disposing && _host.Configuration.DeveloperMode)
                    _collisionStatus.Text = error.Message;
            }
            finally
            {
                if (!IsDisposed && !Disposing)
                    _collisionScan.Enabled = true;
            }
        }

        private void ToggleCollision(int index)
        {
            if (index < 0 || !_host.Configuration.DeveloperMode || _collisionGeneration != _host.WorldGeneration)
            {
                return;
            }

            var row = _collisions.Rows[index];
            if (!(row.Tag is CollisionHit hit))
            {
                return;
            }

            try
            {
                _collisionInspector.Toggle(hit);
                UpdateCollisionRow(row, hit.Enabled);
                _collisionStatus.Text = hit.Enabled ? "Collision on." : "Collision off. Double-click to turn it back on.";
            }
            catch (Exception error)
            {
                _collisionStatus.Text = error.Message;
            }
        }

        private static void UpdateCollisionRow(DataGridViewRow row, bool enabled)
        {
            var status = row.Cells[0];
            status.Value = enabled ? "On" : "Off";
            status.Style.ForeColor = enabled ? WorkbenchTheme.Green : WorkbenchTheme.PaleRed;
            status.Style.SelectionForeColor = status.Style.ForeColor;
        }

        private void MarkCollisionPoints(Vector3[] points, int generation, CancellationToken cancellation)
        {
            foreach (var point in points)
            {
                if (!_host.Configuration.DeveloperMode || _host.WorldGeneration != generation ||
                    _host.IsSwitchingTerritory || _host.Disposed || cancellation.IsCancellationRequested)
                {
                    return;
                }

                // 原生命中点为 Y 轴向上，ShowOmen 接收 ACT 坐标。
                VfxManager.ShowOmen("general_1bf", new Vector3(point.X, point.Z, point.Y), 0f, Vector3.One,
                    3d, _collisionInspector, cancellation: cancellation);
            }
        }

        private void DisposeCollisionTools()
        {
            if (_collisionLifetime.IsCancellationRequested)
            {
                return;
            }

            _collisionLifetime.Cancel();
            _collisionLifetime.Dispose();
            RestoreCollisionChanges();
            _collisionTab.Dispose();
        }

        private void RestoreCollisionChanges()
        {
            try
            {
                _collisionInspector.Restore();
            }
            catch (Exception error)
            {
                _host.LogWarning("Could not restore a collider: " + error.Message);
            }
        }

        private void RefreshCollisionResults()
        {
            var visible = _tabs.TabPages.Contains(_collisionTab);
            if (!_host.Configuration.DeveloperMode)
            {
                if (visible)
                {
                    _tabs.TabPages.Remove(_collisionTab);
                    _collisionGeneration = null;
                    _collisions.Rows.Clear();
                    _collisionStatus.Text = "Click Scan. Double-click a row to turn its collision on or off.";
                    RestoreCollisionChanges();
                }
                return;
            }

            if (!visible)
            {
                _tabs.TabPages.Add(_collisionTab);
            }

            if (!_collisionGeneration.HasValue || _collisionGeneration.Value == _host.WorldGeneration)
                return;

            _collisionGeneration = null;
            _collisions.Rows.Clear();
            _collisionStatus.Text = "The zone has changed. Scan again.";
        }
    }
}
