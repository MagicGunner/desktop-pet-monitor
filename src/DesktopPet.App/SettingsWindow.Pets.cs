using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using DesktopPet.Core;

namespace DesktopPet.App;

public sealed partial class SettingsWindow
{
    async Task<string?> Folder()
    {
        var items = await StorageProvider.OpenFolderPickerAsync(new() { AllowMultiple = false });
        return items.FirstOrDefault()?.TryGetLocalPath();
    }

    async Task<string[]> Files(string extension, bool multiple = true)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new()
        {
            AllowMultiple = multiple,
            FileTypeFilter = [new(extension) { Patterns = ["*." + extension] }],
        });
        return files.Select(f => f.TryGetLocalPath()).OfType<string>().ToArray();
    }

    Control Pets()
    {
        var e = vm.PetEditor;
        var library = Section(
            L("角色资源库", "Character library"),
            L("点击角色卡片立即预览，导入为独立副本", "Select a character to preview; imports are isolated copies"));
        var center = Column(10);
        var properties = Column(10);
        var root = Column(12);
        var cards = Column(7);
        var thumbnails = new List<IDisposable>();
        bool viewClosed = false;
        int thumbnailVersion = 0;

        cleanup.Add(() =>
        {
            viewClosed = true;
            thumbnailVersion++;
            foreach (var t in thumbnails) t.Dispose();
            thumbnails.Clear();
        });

        var preview = new AnimationPreview { Height = 236 };
        var studioTitle = new TextBlock { FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = Palette.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis };
        var studioBadgeHost = new ContentControl { VerticalAlignment = VerticalAlignment.Center };
        var counter = new TextBlock { FontSize = 12, Foreground = Palette.TextMuted, TextWrapping = TextWrapping.Wrap };
        var actionPills = new WrapPanel { Orientation = Orientation.Horizontal };
        var issuesBanner = new Border
        {
            Background = Palette.WarningSoftBg,
            BorderBrush = Palette.Warning,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 7),
            IsVisible = false,
        };
        var issuesText = new TextBlock { FontSize = 11, Foreground = Palette.Warning, TextWrapping = TextWrapping.Wrap };
        issuesBanner.Child = issuesText;

        var frames = new ListBox { Height = 165 };
        ScrollViewer.SetHorizontalScrollBarVisibility(frames, ScrollBarVisibility.Disabled);

        bool rebuilding = false;

        // Left column: Character cards list + Import hub
        var cardsScroll = new ScrollViewer
        {
            MaxHeight = 330,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = cards,
        };
        library.Children.Add(cardsScroll);
        library.Children.Add(Divider());
        library.Children.Add(new TextBlock
        {
            Text = L("导入新角色", "Import character"),
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.TextPrimary,
        });
        var newName = new TextBox
        {
            PlaceholderText = L("多张 PNG 创建时的角色名称", "Name when creating from PNGs"),
            Text = "My pet",
            MinHeight = 34,
        };
        library.Children.Add(newName);
        library.Children.Add(AsyncButton(L("导入角色文件夹", "Import character folder"), async () =>
        {
            if (await Folder() is { } f) await e.ImportFolderAsync(f);
        }, styleClass: "primary"));
        library.Children.Add(AsyncButton(L("导入 ZIP 角色包", "Import ZIP pack"), async () =>
        {
            var f = await Files("zip", false);
            if (f.Length > 0) await e.ImportZipAsync(f[0]);
        }));
        library.Children.Add(AsyncButton(L("多张 PNG 创建角色", "Create from PNG frames"), async () =>
        {
            var f = await Files("png");
            if (f.Length > 0) await e.ImportFramesAsync(f, string.IsNullOrWhiteSpace(newName.Text) ? "Pet" : newName.Text);
        }));

        // Center column: Animation studio
        var studioHeader = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        studioHeader.Children.Add(studioTitle);
        Grid.SetColumn(studioBadgeHost, 1);
        studioHeader.Children.Add(studioBadgeHost);
        center.Children.Add(studioHeader);
        center.Children.Add(Divider());

        var stage = new Border
        {
            Child = preview,
            ClipToBounds = true,
            Height = 256,
            Background = UiTheme.CheckerboardBrush(vm.Settings.LightTheme),
            BorderBrush = Palette.ElevatedBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(8),
        };
        center.Children.Add(stage);

        center.Children.Add(new TextBlock { Text = L("动作切换", "Actions"), FontSize = 12, Foreground = Palette.TextMuted });
        center.Children.Add(actionPills);

        center.Children.Add(EqualRow(
            StyledButton("▶ " + L("播放", "Play"), preview.Resume),
            StyledButton("❚❚ " + L("暂停", "Pause"), preview.Pause),
            StyledButton("↺ " + L("重播", "Restart"), preview.Restart)));

        var counterBox = new Border
        {
            Background = Palette.ElevatedBg,
            BorderBrush = Palette.ElevatedBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 6),
            Child = counter,
        };
        center.Children.Add(counterBox);
        center.Children.Add(issuesBanner);

        var activateBtn = AsyncButton("✓ " + L("启用并设为默认", "Use as default"), e.ActivateAsync, styleClass: "primary");
        var deletePetBtn = AsyncButton(L("删除角色", "Delete character"), e.DeletePetAsync, styleClass: "danger");
        center.Children.Add(EqualRow(activateBtn, deletePetBtn));
        var copyPetBtn = AsyncButton(L("创建可编辑副本", "Create editable copy"), async () =>
        {
            if (e.Resource is { } pet && !e.CanEdit) await e.ImportFolderAsync(pet.Directory);
        });
        center.Children.Add(copyPetBtn);

        center.Children.Add(Divider());
        center.Children.Add(new TextBlock
        {
            Text = L("PNG 帧序列 · 点击单帧暂停预览", "PNG frames · click a frame to inspect"),
            FontSize = 12,
            Foreground = Palette.TextMuted,
        });
        center.Children.Add(frames);

        var moveUpBtn = AsyncButton("↑ " + L("前移帧", "Move earlier"), () => e.MoveFrameAsync(frames.SelectedIndex, frames.SelectedIndex - 1));
        var moveDownBtn = AsyncButton("↓ " + L("后移帧", "Move later"), () => e.MoveFrameAsync(frames.SelectedIndex, frames.SelectedIndex + 1));
        center.Children.Add(EqualRow(moveUpBtn, moveDownBtn));

        frames.SelectionChanged += (_, _) =>
        {
            if (!rebuilding && frames.SelectedIndex >= 0) preview.Seek(frames.SelectedIndex);
        };

        async void LoadThumbnail(Image image, string? path, int version)
        {
            if (path is null) return;
            try
            {
                var bitmap = await Task.Run(() => PetAssets.LoadThumbnail(path, 96));
                if (viewClosed || version != thumbnailVersion)
                {
                    bitmap.Dispose();
                    return;
                }
                thumbnails.Add(bitmap);
                image.Source = bitmap;
            }
            catch { }
        }

        void UpdateButtonsState()
        {
            var tone = e.IsBusy
                ? MessageTone.Working
                : e.Status.Contains("失败", StringComparison.Ordinal) || e.Status.Contains("Failed", StringComparison.Ordinal)
                    ? MessageTone.Error
                    : e.Issues.Count > 0
                        ? MessageTone.Warning
                        : MessageTone.Success;
            if (!string.IsNullOrEmpty(e.Status)) SetMessage(e.Status, tone);

            cards.IsEnabled = !e.IsBusy;
            properties.IsEnabled = e.CanEdit && !e.IsBusy;
            deletePetBtn.IsEnabled = e.CanEdit && !e.IsBusy;
            copyPetBtn.IsVisible = e.Resource is not null && !e.CanEdit;
            copyPetBtn.IsEnabled = !e.IsBusy;
            moveUpBtn.IsEnabled = e.CanEdit && !e.IsBusy && e.Frames.Count > 1;
            moveDownBtn.IsEnabled = e.CanEdit && !e.IsBusy && e.Frames.Count > 1;
            var isAlreadyActive = e.Resource is { } res && res.Directory == e.ActiveDirectory;
            activateBtn.IsEnabled = !e.IsBusy && e.Resource is not null && !isAlreadyActive;
            activateBtn.Content = new TextBlock
            {
                Text = isAlreadyActive ? "✓ " + L("当前已启用", "Active default") : "✓ " + L("启用并设为默认", "Use as default"),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
            };
        }

        void UpdateFrameCounter()
        {
            if (preview.Error is { } err)
            {
                counter.Text = err;
                counter.Foreground = Palette.Danger;
                return;
            }
            counter.Foreground = Palette.TextMuted;
            var stateText = preview.IsPaused ? L("已暂停", "Paused") : L("播放中", "Playing");
            var total = e.Frames.Count;
            var current = total > 0 ? Math.Clamp(preview.FrameIndex + 1, 1, total) : 0;
            counter.Text = $"{current} / {total}  ·  {preview.CurrentAction}  ·  {stateText}";
        }

        async void Refresh()
        {
            if (e.Resource is not { } r) return;
            rebuilding = true;
            thumbnailVersion++;
            foreach (var t in thumbnails) t.Dispose();
            thumbnails.Clear();
            cards.Children.Clear();

            var palette = Palette;

            // Build compact horizontal character library cards
            foreach (var item in e.Pets)
            {
                var dir = item.Directory;
                var isSelected = dir == r.Directory;
                var isActive = dir == e.ActiveDirectory;

                var thumbFrame = new Border
                {
                    Width = 54,
                    Height = 54,
                    CornerRadius = new CornerRadius(8),
                    Background = UiTheme.CheckerboardBrush(vm.Settings.LightTheme),
                    BorderBrush = palette.ElevatedBorder,
                    BorderThickness = new Thickness(1),
                    ClipToBounds = true,
                    Padding = new Thickness(3),
                };
                var thumb = new Image { Stretch = Stretch.Uniform };
                thumbFrame.Child = thumb;
                LoadThumbnail(thumb, item.ThumbnailPath, thumbnailVersion);

                var info = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
                info.Children.Add(new TextBlock
                {
                    Text = item.Name,
                    FontSize = 13,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = palette.TextPrimary,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                });

                var badgeStrip = new WrapPanel { Orientation = Orientation.Horizontal };
                var actionsCountText = $"{item.ActionCount} {L("动作", "actions")}";
                var countChip = UiTheme.Badge(actionsCountText, palette.TextMuted, palette.SurfaceBg, fontSize: 10);
                countChip.Margin = new Thickness(0, 0, 5, 3);
                badgeStrip.Children.Add(countChip);

                if (isActive)
                {
                    var activeChip = UiTheme.Badge("● " + L("已启用", "Active"), palette.Success, palette.SuccessSoftBg, fontSize: 10);
                    activeChip.Margin = new Thickness(0, 0, 5, 3);
                    badgeStrip.Children.Add(activeChip);
                }
                if (item.IsReadOnly)
                {
                    var roChip = UiTheme.Badge(L("内置", "Built-in"), palette.TextMuted, palette.SurfaceBg, fontSize: 10);
                    roChip.Margin = new Thickness(0, 0, 5, 3);
                    badgeStrip.Children.Add(roChip);
                }
                info.Children.Add(badgeStrip);

                var cardGrid = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                    ColumnSpacing = 10,
                };
                cardGrid.Children.Add(thumbFrame);
                Grid.SetColumn(info, 1);
                cardGrid.Children.Add(info);

                var petCard = new Button
                {
                    Background = isSelected ? palette.AccentSoftBg : palette.ElevatedBg,
                    BorderBrush = isSelected ? palette.AccentBright : palette.ElevatedBorder,
                    BorderThickness = new Thickness(isSelected ? 1.5 : 1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(9),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Content = cardGrid,
                };
                Avalonia.Automation.AutomationProperties.SetName(petCard,item.Name);
                petCard.Click += async (_, _) =>
                {
                    if (!e.IsBusy && e.Resource?.Directory != dir)
                        await e.SelectPetAsync(dir);
                };
                cards.Children.Add(petCard);
            }

            // Center studio header & badges
            studioTitle.Text = r.Manifest.Name;
            studioBadgeHost.Content = r.Directory == e.ActiveDirectory
                ? UiTheme.Badge("● " + L("当前默认", "Active default"), palette.Success, palette.SuccessSoftBg)
                : !e.CanEdit
                    ? UiTheme.Badge(L("内置只读", "Built-in (read-only)"), palette.TextMuted, palette.ElevatedBg)
                    : UiTheme.Badge(L("可编辑", "Editable"), palette.AccentBright, palette.AccentSoftBg);

            // Action quick-select pills
            actionPills.Children.Clear();
            foreach (var actionKey in e.Actions)
            {
                var actionNameKey = actionKey;
                var isCurrent = actionKey == e.SelectedAction;
                var pill = new Button
                {
                    Content = new TextBlock { Text = actionKey, FontSize = 12 },
                    Padding = new Thickness(10, 4),
                    MinHeight = 28,
                    Margin = new Thickness(0, 0, 6, 6),
                };
                if (isCurrent) pill.Classes.Add("accent-active");
                pill.Click += (_, _) =>
                {
                    if (!rebuilding) e.SelectAction(actionNameKey);
                };
                actionPills.Children.Add(pill);
            }

            // Issues banner
            if (e.Issues.Count > 0)
            {
                issuesText.Text = string.Join("\n", e.Issues.Take(4).Select(i => $"⚠ {i.Path}: {i.Message}"));
                issuesBanner.IsVisible = true;
            }
            else
            {
                issuesBanner.IsVisible = false;
            }

            // Frames list
            frames.ItemsSource = e.Frames
                .Select((f, i) => $"{i + 1:000}  ·  {f.Width}×{f.Height}  ·  {Path.GetFileName(f.Path)}")
                .ToArray();

            // Right column: Action & character properties
            properties.Children.Clear();
            properties.Children.Add(new TextBlock
            {
                Text = L("角色与动作属性", "Action properties"),
                FontSize = 15,
                FontWeight = FontWeight.SemiBold,
                Foreground = palette.TextPrimary,
            });
            properties.Children.Add(Divider());

            if (!e.CanEdit)
            {
                properties.Children.Add(new Border
                {
                    Background = palette.AccentSoftBg,
                    BorderBrush = palette.AccentBorder,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(10, 8),
                    Child = new TextBlock
                    {
                        Text = L("内置角色可以直接启用。若要修改动作，请先创建可编辑副本。", "Use this built-in pet directly or create an editable copy to change its actions."),
                        FontSize = 11,
                        Foreground = palette.AccentBright,
                        TextWrapping = TextWrapping.Wrap,
                    },
                });
            }

            if (e.Action is { } a)
            {
                Input(properties, L("角色名称", "Character name"), r.Manifest.Name, v => r.Manifest.Name = v);
                Number(properties, "FPS", a.Fps, 1, 60, v => a.Fps = v);
                Toggle(properties, L("循环播放", "Loop animation"), a.Loop, v => a.Loop = v);
                Number(properties, L("播放速度 %", "Speed %"), a.Speed * 100, 10, 400, v => a.Speed = v / 100, increment: 10);
                Number(properties, L("动作缩放 %", "Action scale %"), a.Scale * 100, 10, 400, v => a.Scale = v / 100, increment: 10);
                Number(properties, L("水平偏移 (X)", "X offset"), a.OffsetX, -2048, 2048, v => a.OffsetX = v);
                Number(properties, L("垂直偏移 (Y)", "Y offset"), a.OffsetY, -2048, 2048, v => a.OffsetY = v);
                Number(properties, L("状态优先级", "Priority"), a.Priority, 0, 1000, v => a.Priority = (int)v);
                Input(properties, L("默认动作", "Default action"), r.Manifest.DefaultState, v => r.Manifest.DefaultState = v);
                Input(properties, L("回退动作", "Fallback action"), r.Manifest.FallbackState, v => r.Manifest.FallbackState = v);
                properties.Children.Add(AsyncButton(L("保存动作属性", "Save action properties"), e.SaveAsync, styleClass: "primary"));
            }

            properties.Children.Add(Divider());
            properties.Children.Add(new TextBlock
            {
                Text = L("添加 / 替换 / 删除动作", "Manage actions"),
                FontSize = 13,
                FontWeight = FontWeight.SemiBold,
                Foreground = palette.TextPrimary,
            });
            var actionNameBox = new TextBox
            {
                Text = e.SelectedAction,
                PlaceholderText = L("动作名称（贴边动画填 Hidden）", "Action name (Hidden for edge docking)"),
                MinHeight = 34,
            };
            properties.Children.Add(actionNameBox);
            properties.Children.Add(AsyncButton(L("PNG 新增 / 替换动作", "PNGs: add / replace action"), async () =>
            {
                var f = await Files("png");
                if (f.Length > 0) await e.ReplaceActionAsync(string.IsNullOrWhiteSpace(actionNameBox.Text) ? "Idle" : actionNameBox.Text, f);
            }));
            properties.Children.Add(AsyncButton(L("导入动作文件夹", "Import action folder"), async () =>
            {
                if (await Folder() is { } f) await e.ImportActionFolderAsync(string.IsNullOrWhiteSpace(actionNameBox.Text) ? "Idle" : actionNameBox.Text, f);
            }));
            properties.Children.Add(AsyncButton(L("删除当前动作", "Delete current action"), e.DeleteActionAsync, styleClass: "danger"));

            properties.Children.Add(Divider());
            CopyPath(properties, r.Directory, L("角色目录", "Character directory"));

            rebuilding = false;
            UpdateButtonsState();
            await preview.LoadAsync(r.Directory, e.SelectedAction);
            UpdateFrameCounter();
        }

        root.Children.Add(Columns(Card(library), Card(center), Card(properties)));

        e.Changed += UpdateButtonsState;
        e.ResourceChanged += Refresh;
        preview.FrameChanged += UpdateFrameCounter;
        cleanup.Add(() =>
        {
            e.Changed -= UpdateButtonsState;
            e.ResourceChanged -= Refresh;
            preview.FrameChanged -= UpdateFrameCounter;
            preview.Dispose();
        });

        _ = e.InitializeAsync();
        return root;
    }
}
