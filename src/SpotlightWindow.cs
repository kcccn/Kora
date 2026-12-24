using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Kora
{
    internal class SpotlightWindow : ReusableWindow
    {
        private static readonly SolidColorBrush BrushSelectedRow = CreateFrozenBrush(0x88, 0x25, 0x63, 0xEB);

        private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush brush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        private List<AppEntry> _allApps;
        private TextBox _searchBox;
        private StackPanel _resultsPanel;
        private Border _resultsDivider;
        private List<AppEntry> _currentResults = new List<AppEntry>();
        private readonly List<Border> _resultRows = new List<Border>();
        private int _selectedIndex = 0;
        private int _renderGeneration = 0;

        public SpotlightWindow(List<AppEntry> allApps)
        {
            _allApps = allApps ?? new List<AppEntry>();

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Width = 640;
            SizeToContent = SizeToContent.Height;
            FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI");

            BuildUI();

            Deactivated += delegate
            {
                if (IsVisible) Hide();
            };

            PreviewKeyDown += OnPreviewKeyDown;
        }

        private void BuildUI()
        {
            Border card = new Border
            {
                CornerRadius = new CornerRadius(18),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xE8, 0x18, 0x1B, 0x24)),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x48, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(0, 12, 0, 10)
            };

            StackPanel main = new StackPanel();

            // Search row
            Grid searchRow = new Grid { Margin = new Thickness(18, 2, 18, 2) };
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock mag = new TextBlock
            {
                Text = "\uE721",
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = 20,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xAA, 0xFF, 0xFF, 0xFF)),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            };
            Grid.SetColumn(mag, 0);
            searchRow.Children.Add(mag);

            _searchBox = new TextBox
            {
                FontSize = 20,
                Foreground = Brushes.White,
                CaretBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x60, 0xA5, 0xFA)),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            _searchBox.TextChanged += delegate { UpdateResults(); };
            Grid.SetColumn(_searchBox, 1);
            searchRow.Children.Add(_searchBox);

            TextBlock hint = new TextBlock
            {
                Text = "Alt + Space",
                FontSize = 11,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x70, 0xFF, 0xFF, 0xFF)),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0)
            };
            Grid.SetColumn(hint, 2);
            searchRow.Children.Add(hint);

            main.Children.Add(searchRow);

            _resultsDivider = new Border
            {
                Height = 1,
                Margin = new Thickness(16, 10, 16, 6),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF)),
                Visibility = Visibility.Collapsed
            };
            main.Children.Add(_resultsDivider);

            _resultsPanel = new StackPanel
            {
                Margin = new Thickness(8, 0, 8, 0)
            };
            main.Children.Add(_resultsPanel);

            card.Child = main;
            Content = card;
        }

        public void SetApps(List<AppEntry> allApps)
        {
            _allApps = allApps ?? new List<AppEntry>();
            if (IsVisible) UpdateResults();
        }

        public void ShowCentered()
        {
            Left = (SystemParameters.PrimaryScreenWidth - Width) / 2.0;
            Top = Math.Max(90, SystemParameters.PrimaryScreenHeight * 0.22);
            _searchBox.Text = "";
            UpdateResults();
            Show();
            Activate();
            _searchBox.Focus();
        }

        private void UpdateResults()
        {
            string q = (_searchBox.Text ?? "").Trim();
            _currentResults.Clear();

            if (string.IsNullOrEmpty(q))
            {
                // Show top 6 quick apps
                for (int i = 0; i < Math.Min(6, _allApps.Count); i++)
                {
                    _currentResults.Add(_allApps[i]);
                }
            }
            else
            {
                // Match prefixes before substrings.
                List<AppEntry> prefix = new List<AppEntry>();
                List<AppEntry> contains = new List<AppEntry>();
                for (int i = 0; i < _allApps.Count; i++)
                {
                    AppEntry a = _allApps[i];
                    int idx = a.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase);
                    if (idx == 0) prefix.Add(a);
                    else if (idx > 0) contains.Add(a);
                }

                for (int i = 0; i < prefix.Count && _currentResults.Count < 8; i++) _currentResults.Add(prefix[i]);
                for (int i = 0; i < contains.Count && _currentResults.Count < 8; i++) _currentResults.Add(contains[i]);

                string encoded = Uri.EscapeDataString(q);
                _currentResults.Add(new AppEntry
                {
                    Name = "搜索网页: " + q,
                    Subtitle = "在默认浏览器中搜索",
                    Glyph = "\uE774",
                    AccentHex = "#0EA5E9",
                    IsSpecial = true,
                    CustomAction = delegate
                    {
                        try { Process.Start("https://www.bing.com/search?q=" + encoded); } catch { }
                    }
                });
            }

            _selectedIndex = 0;
            RenderResults();
        }

        private void UpdateSelectionVisual(int newIndex)
        {
            if (newIndex < 0 || newIndex >= _resultRows.Count) return;
            if (_selectedIndex >= 0 && _selectedIndex < _resultRows.Count)
            {
                _resultRows[_selectedIndex].Background = Brushes.Transparent;
            }
            _selectedIndex = newIndex;
            _resultRows[_selectedIndex].Background = BrushSelectedRow;
        }

        private void RenderResults()
        {
            int gen = ++_renderGeneration;
            _resultsPanel.Children.Clear();
            _resultRows.Clear();
            _resultsDivider.Visibility = _currentResults.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            for (int i = 0; i < _currentResults.Count; i++)
            {
                int index = i;
                AppEntry entry = _currentResults[i];
                bool selected = (i == _selectedIndex);

                Border row = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(12, 8, 12, 8),
                    Margin = new Thickness(2, 1, 2, 1),
                    Cursor = Cursors.Hand,
                    Background = selected ? BrushSelectedRow : Brushes.Transparent
                };

                Grid g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                Border iconHost = new Border
                {
                    Width = 30,
                    Height = 30,
                    Margin = new Thickness(0, 0, 12, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };

                if (entry.Icon != null && !entry.IsSpecial)
                {
                    iconHost.Child = new Image
                    {
                        Source = entry.Icon,
                        Width = 30,
                        Height = 30
                    };
                }
                else
                {
                    System.Windows.Media.Color bg = (System.Windows.Media.Color)ColorConverter.ConvertFromString(entry.AccentHex ?? "#3B82F6");
                    iconHost.CornerRadius = new CornerRadius(8);
                    iconHost.Background = new SolidColorBrush(bg);
                    iconHost.Child = new TextBlock
                    {
                        Text = entry.Glyph ?? "\uE737",
                        FontFamily = new FontFamily("Segoe MDL2 Assets"),
                        FontSize = 15,
                        Foreground = Brushes.White,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };

                    if (!entry.IsSpecial)
                    {
                        AppEntry capturedEntry = entry;
                        Border capturedHost = iconHost;
                        ThreadPool.QueueUserWorkItem(delegate
                        {
                            ImageSource loaded = AppIndexer.GetIconLazy(capturedEntry);
                            if (loaded != null)
                            {
                                try
                                {
                                    Dispatcher.BeginInvoke((Action)delegate
                                    {
                                        if (_renderGeneration != gen) return;
                                        capturedHost.Background = Brushes.Transparent;
                                        capturedHost.CornerRadius = new CornerRadius(0);
                                        capturedHost.Child = new Image
                                        {
                                            Source = loaded,
                                            Width = 30,
                                            Height = 30
                                        };
                                    });
                                }
                                catch { }
                            }
                        });
                    }
                }
                Grid.SetColumn(iconHost, 0);
                g.Children.Add(iconHost);

                StackPanel texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                texts.Children.Add(new TextBlock
                {
                    Text = entry.Name,
                    FontSize = 14,
                    FontWeight = FontWeights.Medium,
                    Foreground = Brushes.White,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                if (!string.IsNullOrEmpty(entry.Subtitle))
                {
                    texts.Children.Add(new TextBlock
                    {
                        Text = entry.Subtitle,
                        FontSize = 11,
                        Foreground = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xB0, 0xFF, 0xFF, 0xFF)),
                        TextTrimming = TextTrimming.CharacterEllipsis
                    });
                }
                Grid.SetColumn(texts, 1);
                g.Children.Add(texts);

                row.Child = g;
                row.MouseEnter += delegate
                {
                    if (_selectedIndex != index)
                    {
                        UpdateSelectionVisual(index);
                    }
                };
                row.MouseLeftButtonUp += delegate
                {
                    ExecuteSelected(index);
                };

                _resultRows.Add(row);
                _resultsPanel.Children.Add(row);
            }
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Hide();
                e.Handled = true;
            }
            else if (e.Key == Key.Down)
            {
                if (_currentResults.Count > 0)
                {
                    UpdateSelectionVisual((_selectedIndex + 1) % _currentResults.Count);
                }
                e.Handled = true;
            }
            else if (e.Key == Key.Up)
            {
                if (_currentResults.Count > 0)
                {
                    UpdateSelectionVisual((_selectedIndex - 1 + _currentResults.Count) % _currentResults.Count);
                }
                e.Handled = true;
            }
            else if (e.Key == Key.Enter)
            {
                ExecuteSelected(_selectedIndex);
                e.Handled = true;
            }
        }

        private void ExecuteSelected(int index)
        {
            if (index < 0 || index >= _currentResults.Count) return;
            AppEntry entry = _currentResults[index];
            Hide();
            AppIndexer.Launch(entry, false);
        }
    }
}
