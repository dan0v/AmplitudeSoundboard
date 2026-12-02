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
using Amplitude.Models;
using Amplitude.ViewModels;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using System.Linq;

namespace Amplitude.Views
{
    public partial class SoundBoardGridItem : UserControl
    {
        public SoundBoardGridItem()
        {
            InitializeComponent();
            this.grd_Control.PointerPressed += Control_PointerPressed;
            this.grd_Control.AddHandler(DragDrop.DragOverEvent, Control_DragOver);
            this.grd_Control.AddHandler(DragDrop.DropEvent, Control_Drop);
        }

        private void Control_PointerPressed(object? sender, Avalonia.Input.PointerPressedEventArgs e)
        {
            if (!e.Handled && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                SoundClip? Model = ((SoundBoardGridItemViewModel?)DataContext)?.Model;
                if (Model != null && !string.IsNullOrEmpty(Model.Id))
                {
                    Model.PlayAudio();
                }
            }
            else if (!e.Handled && e.GetCurrentPoint(this).Properties.IsMiddleButtonPressed)
            {
                SoundClip? Model = ((SoundBoardGridItemViewModel?)DataContext)?.Model;
                if (Model != null && !string.IsNullOrEmpty(Model.Id))
                {
                    Model.AddAudioToQueue();
                }
            }
        }

        private void Control_DragOver(object? sender, DragEventArgs e)
        {
            e.DragEffects = e.DataTransfer.Contains(DataFormat.File) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void Control_Drop(object? sender, DragEventArgs e)
        {
            e.Handled = true;

            SoundBoardGridItemViewModel? viewModel = (SoundBoardGridItemViewModel?)DataContext;
            if (viewModel == null || !e.DataTransfer.Contains(DataFormat.File))
            {
                return;
            }

            string[] paths = e.DataTransfer.TryGetFiles()
                ?.Select(f => f.TryGetLocalPath())
                .Where(p => !string.IsNullOrEmpty(p))
                .Select(p => p!)
                .ToArray() ?? [];

            // Prefer the first valid audio file of the selection, if one was dragged
            string? audioFile = paths.FirstOrDefault(p => BrowseIO.ValidAudioFile(p, generateErrors: false)) ?? paths.FirstOrDefault();

            if (!string.IsNullOrEmpty(audioFile))
            {
                viewModel.CreateClipFromDroppedAudioFile(audioFile);
            }
        }
    }
}
