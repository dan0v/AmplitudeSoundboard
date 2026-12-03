/*
    AmplitudeSoundboard
    Copyright (C) 2021-2026 dan0v
    https://git.dan0v.com/AmplitudeSoundboard

    This file is part of AmplitudeSoundboard.

    AmplitudeSoundboard is free software: you can redistribute it and/or modify
    it under the terms of the GNU General Public License as published by
    the Free Software Foundation, either version 3 of the License, or
    (at your option) any later version.

    AmplitudeSoundboard is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
    GNU General Public License for more details.

    You should have received a copy of the GNU General Public License
    along with AmplitudeSoundboard.  If not, see <https://www.gnu.org/licenses/>.
*/

using Amplitude.Helpers;
using Amplitude.Localization;
using Amplitude.Models;
using Amplitude.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Amplitude.Views
{
    public partial class SoundBoardGridItem : UserControl
    {
        // How long the left mouse button must be held down on a tile before it can be dragged within the grid
        private const int TILE_DRAG_HOLD_DELAY_MS = 200;

        // Wiggle feedback while a tile drag is in progress
        private const double WIGGLE_ANGLE = 1.0;
        private const int WIGGLE_CYCLE_MS = 250;
        private const int WIGGLE_TIMER_INTERVAL_MS = 15;

        // Tile currently hovered by the tile drag in progress, if any
        private static SoundBoardGridItem? _activeTileDragTarget;

        private bool _tileDragInProgress = false;
        private bool _leftButtonPressed = false;
        private int _pressToken = 0;

        private readonly RotateTransform _wiggleRotate = new(0);
        private DispatcherTimer? _wiggleTimer;
        private long _wiggleStartMs;

        public SoundBoardGridItem()
        {
            InitializeComponent();
            this.grd_Control.PointerPressed += Control_PointerPressed;
            this.grd_Control.PointerMoved += Control_PointerMoved;
            this.grd_Control.PointerReleased += Control_PointerReleased;
            // DragEnter must be handled as well as DragOver, or the cursor shows the default effects
            // when moving from one tile to another
            this.grd_Control.AddHandler(DragDrop.DragEnterEvent, Control_DragOver);
            this.grd_Control.AddHandler(DragDrop.DragOverEvent, Control_DragOver);
            this.grd_Control.AddHandler(DragDrop.DragLeaveEvent, Control_DragLeave);
            this.grd_Control.AddHandler(DragDrop.DropEvent, Control_Drop);
            this.DetachedFromVisualTree += (_, _) => StopTileDragInvolvement();
        }

        private async void Control_PointerPressed(object? sender, PointerPressedEventArgs e)
        {
            SoundClip? Model = ((SoundBoardGridItemViewModel?)DataContext)?.Model;

            if (!e.Handled && e.GetCurrentPoint(this).Properties.IsMiddleButtonPressed)
            {
                if (Model != null && !string.IsNullOrEmpty(Model.Id))
                {
                    Model.AddAudioToQueue();
                }
                return;
            }

            if (e.Handled || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                return;
            }

            if (Model == null || string.IsNullOrEmpty(Model.Id))
            {
                // Tiles without a Sound Clip cannot be played or dragged
                return;
            }

            // Capture the pointer, so releasing it outside of this tile is still registered
            e.Pointer.Capture(this.grd_Control);
            _leftButtonPressed = true;

            int pressToken = ++_pressToken;
            await Task.Delay(TILE_DRAG_HOLD_DELAY_MS);

            // The button was released before the hold delay elapsed, or a newer press was started
            if (pressToken != _pressToken || !_leftButtonPressed || _tileDragInProgress)
            {
                return;
            }

            // The button is still being held; start dragging this tile within the grid.
            // The drag stays within the application, so it is tracked manually instead of using
            // platform drag and drop: compositors do not reliably render cursors of X11 drag sources
            _tileDragInProgress = true;

            // Show a move cursor for the duration of the drag, while the pointer is captured by this tile
            this.grd_Control.Cursor = new Cursor(StandardCursorType.DragMove);

            // Show a swap tooltip while hovering this tile, and any tile it is dragged over
            ShowSwapTooltip();

            // Wiggle the dragged tile while the drag is in progress
            StartWiggle();
        }

        private void Control_PointerMoved(object? sender, PointerEventArgs e)
        {
            if (!_tileDragInProgress)
            {
                return;
            }

            SoundBoardGridItem? target = GetTileUnderPointer(e);

            // Dropping the tile back onto itself does nothing
            if (target == this)
            {
                target = null;
            }

            // Wiggle the tile a drop would land on, and show a swap tooltip for it
            if (_activeTileDragTarget != target)
            {
                _activeTileDragTarget?.StopWiggle();
                _activeTileDragTarget?.RestoreTooltip();
                _activeTileDragTarget = target;
                target?.StartWiggle();
                target?.ShowSwapTooltip();
            }
        }

        private SoundBoardGridItem? GetTileUnderPointer(PointerEventArgs e)
        {
            TopLevel? topLevel = TopLevel.GetTopLevel(this);
            if (topLevel == null)
            {
                return null;
            }

            return (topLevel.InputHitTest(e.GetCurrentPoint(topLevel).Position) as Visual)?
                .GetSelfAndVisualAncestors().OfType<SoundBoardGridItem>().FirstOrDefault();
        }

        private void Control_PointerReleased(object? sender, PointerReleasedEventArgs e)
        {
            if (_leftButtonPressed && e.InitialPressMouseButton == MouseButton.Left)
            {
                _leftButtonPressed = false;

                bool tileDrag = _tileDragInProgress;
                SoundBoardGridItem? dropTarget = tileDrag ? GetTileUnderPointer(e) : null;

                if (tileDrag)
                {
                    StopTileDrag();
                }

                if (e.Pointer.Captured == this.grd_Control)
                {
                    e.Pointer.Capture(null);
                }

                // Swap the SoundClips of the dragged tile and the tile it was dropped onto
                if (tileDrag && dropTarget != null && dropTarget != this)
                {
                    SoundBoardGridItemViewModel? viewModel = (SoundBoardGridItemViewModel?)DataContext;
                    SoundBoardGridItemViewModel? targetViewModel = (SoundBoardGridItemViewModel?)dropTarget.DataContext;
                    if (viewModel != null && targetViewModel != null)
                    {
                        viewModel.SwapGridCells(targetViewModel.Row, targetViewModel.Column);
                    }
                }

                // The tile was clicked rather than dragged
                if (!tileDrag && !e.Handled)
                {
                    SoundClip? Model = ((SoundBoardGridItemViewModel?)DataContext)?.Model;
                    if (Model != null && !string.IsNullOrEmpty(Model.Id))
                    {
                        Model.PlayAudio();
                    }
                }
            }
        }

        private void StopTileDrag()
        {
            _tileDragInProgress = false;
            StopWiggle();
            _activeTileDragTarget?.StopWiggle();
            _activeTileDragTarget?.RestoreTooltip();
            _activeTileDragTarget = null;

            // Restore the cursor and tooltip normally shown by this tile
            this.grd_Control.Cursor = ((SoundBoardGridItemViewModel?)DataContext)?.Cursor;
            RestoreTooltip();
        }

        private void ShowSwapTooltip()
        {
            ToolTip.SetTip(this.grd_Control, Localizer.Instance["SwapTilesTooltip"]);
        }

        private void RestoreTooltip()
        {
            ToolTip.SetTip(this.grd_Control, ((SoundBoardGridItemViewModel?)DataContext)?.Model?.PlayAudioTooltip);
        }

        private void RestoreFileDragTooltip()
        {
            // Restore the default tooltip placement at the pointer, which is offset vertically
            ToolTip.SetIsOpen(this.grd_Control, false);
            ToolTip.SetPlacement(this.grd_Control, PlacementMode.Pointer);
            ToolTip.SetVerticalOffset(this.grd_Control, 20);
            RestoreTooltip();
        }

        private void Control_DragOver(object? sender, DragEventArgs e)
        {
            SetDragEffects(e);

            // Show a tooltip describing what dropping the dragged files would do to this tile.
            // The application receives no pointer motion while a platform drag is in progress,
            // so the tooltip is opened manually and positioned below the tile instead of at the pointer
            SoundBoardGridItemViewModel? viewModel = (SoundBoardGridItemViewModel?)DataContext;
            if (e.DragEffects == DragDropEffects.Copy && viewModel != null)
            {
                ToolTip.SetTip(this.grd_Control, viewModel.SoundClipExists
                    ? Localizer.Instance["ReplaceImageTooltip"]
                    : Localizer.Instance["CreateSoundClipFromFileTooltip"]);
                ToolTip.SetPlacement(this.grd_Control, PlacementMode.Bottom);
                ToolTip.SetVerticalOffset(this.grd_Control, 0);
                ToolTip.SetIsOpen(this.grd_Control, true);
            }
            else
            {
                ToolTip.SetIsOpen(this.grd_Control, false);
                ToolTip.SetTip(this.grd_Control, null);
            }
        }

        private void Control_DragLeave(object? sender, DragEventArgs e)
        {
            // Restore the tooltip normally shown by this tile once the dragged files leave it
            RestoreFileDragTooltip();
        }

        private void Control_Drop(object? sender, DragEventArgs e)
        {
            e.Handled = true;

            SoundBoardGridItemViewModel? viewModel = (SoundBoardGridItemViewModel?)DataContext;
            if (viewModel == null)
            {
                return;
            }

            // Restore the tooltip normally shown by this tile; drag leave is not raised on drop
            RestoreFileDragTooltip();

            if (!e.DataTransfer.Contains(DataFormat.File))
            {
                return;
            }

            string[] paths = GetLocalPaths(e.DataTransfer);

            if (viewModel.SoundClipExists)
            {
                // A dropped image file sets the background image of the clip already bound to this tile
                string? imageFile = paths.FirstOrDefault(p => BrowseIO.ValidImage(p, generateErrors: false));
                if (!string.IsNullOrEmpty(imageFile))
                {
                    viewModel.SetBackgroundImageFromDroppedImageFile(imageFile);
                }
                return;
            }

            // Create a clip from the first valid audio file of the selection, if one was dragged
            string? audioFile = paths.FirstOrDefault(p => BrowseIO.ValidAudioFile(p, generateErrors: false));
            if (!string.IsNullOrEmpty(audioFile))
            {
                // If an image was dragged along with the audio, use it as the new clip's background image
                string? imageFile = paths.FirstOrDefault(p => BrowseIO.ValidImage(p, generateErrors: false));
                viewModel.CreateClipFromDroppedAudioFile(audioFile, imageFile);
            }
        }

        private void SetDragEffects(DragEventArgs e)
        {
            // Disallow e.g. dropping a sound clip onto an occupied tile, or an image onto an unoccupied tile
            e.DragEffects = DragDropEffects.None;
            e.Handled = true;

            SoundBoardGridItemViewModel? viewModel = (SoundBoardGridItemViewModel?)DataContext;
            if (viewModel == null)
            {
                return;
            }

            if (!e.DataTransfer.Contains(DataFormat.File))
            {
                return;
            }

            string[] paths = GetLocalPaths(e.DataTransfer);

            if (paths.Length == 0)
            {
                // Some platforms do not expose the payload before the drop; assume it may be valid
                e.DragEffects = DragDropEffects.Copy;
                return;
            }

            if (CanDrop(viewModel, paths))
            {
                e.DragEffects = DragDropEffects.Copy;
            }
        }

        private void StartWiggle()
        {
            if (_wiggleTimer != null)
            {
                // Already wiggling
                return;
            }

            _wiggleStartMs = Environment.TickCount64;
            // Rotate the whole tile, including its border
            this.brd_Tile.RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative);
            this.brd_Tile.RenderTransform = _wiggleRotate;

            _wiggleTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(WIGGLE_TIMER_INTERVAL_MS) };
            _wiggleTimer.Tick += (_, _) =>
            {
                double elapsedMs = Environment.TickCount64 - _wiggleStartMs;
                _wiggleRotate.Angle = WIGGLE_ANGLE * Math.Sin(2 * Math.PI * elapsedMs / WIGGLE_CYCLE_MS);
            };
            _wiggleTimer.Start();
        }

        private void StopWiggle()
        {
            _wiggleTimer?.Stop();
            _wiggleTimer = null;
            _wiggleRotate.Angle = 0;
        }

        private void StopTileDragInvolvement()
        {
            if (_tileDragInProgress)
            {
                // This tile is being dragged and was removed from the grid; end the drag
                StopTileDrag();
                return;
            }

            StopWiggle();
            if (_activeTileDragTarget == this)
            {
                _activeTileDragTarget = null;
                RestoreTooltip();
            }
        }

        private static bool CanDrop(SoundBoardGridItemViewModel viewModel, string[] paths)
        {
            if (viewModel.SoundClipExists)
            {
                // Only image files may be dropped onto an occupied tile, to set the clip's background image
                return paths.Any(p => BrowseIO.ValidImage(p, generateErrors: false));
            }

            // Only audio files may be dropped onto an unoccupied tile, to create a new clip
            return paths.Any(p => BrowseIO.ValidAudioFile(p, generateErrors: false));
        }

        private static string[] GetLocalPaths(IDataTransfer dataTransfer)
        {
            return dataTransfer.TryGetFiles()
                ?.Select(f => f.TryGetLocalPath())
                .Where(p => !string.IsNullOrEmpty(p))
                .Select(p => p!)
                .ToArray() ?? [];
        }
    }
}
