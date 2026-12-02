using MHAchievManager.Forms;
using MHAchievManager.Locale;
using MHAchievManager.Models;
using MHAchievManager.Services;
using MHAchievManager.UI;
using OpenCalligraphy.Core.GameData;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MHAchievManager
{
    public partial class MainForm : Form
    {
        private MenuStrip _menuStrip;
        private LayerListBox _infoLayersBox;
        private LayerListBox _stringLayersBox;
        private Panel _leftCategoryPanel;
        private Panel _rightInspectorPanel;
        private TreeView _categoryTreeView;
        private TreeView _achievementsTreeView;
        private Panel _iconHeaderPanel;
        private PictureBox _picIconPreview;
        private Label _achievTitle;
        private PropertyGrid _achievementPropertyGrid;
        private SplitContainer _rightSplitContainer;
        private ToolStripMenuItem _localeMenu;
        private ToolStripMenuItem _saveChanges;
        private StatusStrip _statusStrip;
        private ToolStripStatusLabel _lblStatusText;
        private ToolStripProgressBar _progressBar;
        private ToolStripStatusLabel _lblDbStatus;
        private ToolStripStatusLabel _lblAchievementsCount;
        private ToolStripStatusLabel _lblObjectsCount;
        private readonly List<(GameLocale.LocaleInfo Info, ToolStripMenuItem MenuItem)> _localeMenuItems = [];
        private string _folderPath;

        public MainForm()
        {
            AppConfig.Load();
            AchievementRepository.Initialize();
            UpkRepository.Initialize();
            InitializeComponent();
            SetApplicationIcon();

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
        }

        private void SetApplicationIcon()
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            _picIconPreview.Image = UpkRepository.Instance.GetBlankIcon();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);

            if (DeviceDpi != 96)
            {
                var currentFont = MainMenuStrip.Font;
                MainMenuStrip.Font = new Font(currentFont.FontFamily, currentFont.Size, currentFont.Style);
                MainMenuStrip.PerformLayout();
            }
        }

        private void InitializeComponent()
        {
            Text = "MH Achievement Manager";
            Size = new Size(1200, 930);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            Font = new("Segoe UI", 9f, FontStyle.Regular);

            _menuStrip = new MenuStrip { Font = Font };
            // --- File Menu ---
            var fileMenu = new ToolStripMenuItem("File");
           
            fileMenu.DropDownItems.Add(new ToolStripMenuItem("Open Achievements...", null, OnOpenAchievementsClicked));
            fileMenu.DropDownItems.Add(new ToolStripMenuItem("Open Game Folder...", null, OnOpenGameFolderClicked));
            fileMenu.DropDownItems.Add(new ToolStripSeparator());
            _saveChanges = new ToolStripMenuItem("Save Changes...", null, OnSaveClicked)
            {
                Enabled = false
            };
            fileMenu.DropDownItems.Add(_saveChanges);

            // --- Edit Menu ---
            var editMenu = new ToolStripMenuItem("Edit");

            var addMenu = new ToolStripMenuItem("Add New", null, OnAddNewAchievementClicked)
            {
                ShortcutKeys = Keys.Control | Keys.N
            };

            var searchMenu = new ToolStripMenuItem("Search...", null, OnSearchAchievementClicked)
            {
                ShortcutKeys = Keys.Control | Keys.F
            };

            var searchBrokenLinkMenu = new ToolStripMenuItem("Search Broken Link", null, OnSearchBrokenLinkClicked);

            editMenu.DropDownItems.Add(addMenu);
            editMenu.DropDownItems.Add(new ToolStripSeparator());
            editMenu.DropDownItems.Add(searchMenu);
            editMenu.DropDownItems.Add(searchBrokenLinkMenu);

            // --- Locale Menu ---
            _localeMenu = new ToolStripMenuItem("Locale");

            foreach (var locale in GameLocale.Locales)
            {
                var item = new ToolStripMenuItem(locale.DisplayName)
                {
                    Tag = locale,
                    Enabled = false, // Disabled by default until language data is loaded
                    CheckOnClick = false
                };

                // Highlight English by default
                if (locale.Code == GameLocale.DefaultLocale)
                {
                    item.Checked = true;
                }

                item.Click += OnLocaleMenuItemClicked;

                _localeMenuItems.Add((locale, item));
                _localeMenu.DropDownItems.Add(item);
            }

            // --- Help Menu ---
            var helpMenu = new ToolStripMenuItem("Help");
            helpMenu.DropDownItems.Add(new ToolStripMenuItem("About...", null, OnAboutClicked));

            _menuStrip.Items.Add(fileMenu);
            _menuStrip.Items.Add(editMenu);
            _menuStrip.Items.Add(_localeMenu);
            _menuStrip.Items.Add(helpMenu);

            Controls.Add(_menuStrip);
            MainMenuStrip = _menuStrip;

            var mainGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };

            mainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170f));
            mainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280f));
            mainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 400f));
            mainGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var layersSidebar = BuildLayersSidebar();

            _leftCategoryPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(5) };
            _rightInspectorPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(5) };

            _categoryTreeView = new LayerTreeView();
            _categoryTreeView.AfterSelect += OnCategoryTreeNodeSelected;
            _leftCategoryPanel.Controls.Add(_categoryTreeView);

            _achievementsTreeView = new LayerTreeView();
            InitializeRightInspectorPanel();

            mainGrid.Controls.Add(layersSidebar, 0, 0);
            mainGrid.Controls.Add(_leftCategoryPanel, 1, 0);
            mainGrid.Controls.Add(_rightInspectorPanel, 2, 0);

            Controls.Add(mainGrid);
            mainGrid.BringToFront();

            InitializeStatusBar();
        }

        private void InitializeStatusBar()
        {
            _statusStrip = new StatusStrip();

            _lblStatusText = new ToolStripStatusLabel("Ready")
            {
                Spring = true,
                TextAlign = ContentAlignment.MiddleLeft
            };

            _progressBar = new ToolStripProgressBar
            {
                Visible = false,
                Width = 300,
                Style = ProgressBarStyle.Blocks
            };

            _lblDbStatus = new ToolStripStatusLabel("Database: Not Loaded")
            {
                BorderSides = ToolStripStatusLabelBorderSides.Right,
                BorderStyle = Border3DStyle.Etched
            };

            _lblAchievementsCount = new ToolStripStatusLabel("Achievements: 0")
            {
                BorderSides = ToolStripStatusLabelBorderSides.Right,
                BorderStyle = Border3DStyle.Etched
            };

            _lblObjectsCount = new ToolStripStatusLabel("Loaded Icons: 0")
            {
                BorderSides = ToolStripStatusLabelBorderSides.Right,
                BorderStyle = Border3DStyle.Etched
            };

            _statusStrip.Items.AddRange(
            [
                _lblAchievementsCount,
                _lblDbStatus,
                _lblObjectsCount,
                _progressBar,
                _lblStatusText
            ]);

            Controls.Add(_statusStrip);
        }

        public void UpdateDbStatus(bool isLoaded)
        {
            _lblDbStatus.Text = isLoaded ? "Database: Loaded" : "Database: Not Loaded";
        }

        public void UpdateAchievCounts(int achievementsCount)
        {
            _lblAchievementsCount.Text = $"Achievements: {achievementsCount}";
        }

        public void UpdateObjectsCounts(int objectsCount)
        {
            _lblObjectsCount.Text = $"Loaded Icons: {objectsCount}";
        }

        public void ShowProgress(string statusText, int current = 0, int total = 100)
        {
            _lblStatusText.Text = statusText;

            if (total > 0)
            {
                _progressBar.Minimum = 0;
                _progressBar.Maximum = total;
                _progressBar.Value = Math.Clamp(current, 0, total);
                _progressBar.Style = ProgressBarStyle.Blocks;
            }
            else
            {
                _progressBar.Style = ProgressBarStyle.Marquee;
            }

            _progressBar.Visible = true;
        }

        public void HideProgress(string readyText = "Ready")
        {
            _progressBar.Visible = false;
            _lblStatusText.Text = readyText;
        }

        private void OnAddNewAchievementClicked(object sender, EventArgs e)
        {
            if (_achievementsTreeView.SelectedNode?.Tag is AchievementInfo selectedAchievement)
            {
                int newId = AchievementRepository.Instance.AddNew(selectedAchievement);
                NavigateToAchievement(newId);
            }
        }

        private void OnSearchAchievementClicked(object sender, EventArgs e)
        {
            using var searchForm = new AchievementSearchForm(0);

            if (searchForm.ShowDialog(this) == DialogResult.OK && (int)searchForm.SelectedId != 0)
            {
                NavigateToAchievement((int)searchForm.SelectedId);
            }
        }

        private void OnSearchBrokenLinkClicked(object sender, EventArgs e)
        {
            if (DataDirectory.Instance == null || DataDirectory.Instance.DataChecksum == 0)
            {
                MessageBox.Show(
                    "DataDirectory is not loaded. Link validation cannot proceed.",
                    "Search Broken Link",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            var allAchievements = AchievementRepository.Instance.AllAchievements.ToList();
            var validIds = new HashSet<int>(allAchievements.Select(a => (int)a.Id));

            uint brokenId = 0;
            string brokenDetails = null;

            foreach (var ach in allAchievements)
            {
                if (ach == null) continue;

                // 1. ParentId check
                if (ach.ParentId != 0)
                {
                    if (ach.ParentId == ach.Id || !validIds.Contains(ach.ParentId))
                    {
                        brokenId = ach.Id;
                        brokenDetails = $"ParentId: {ach.ParentId} (not found or self-reference)";
                        break;
                    }
                }

                // 2. IconPathAssetId check
                if (IsBrokenAsset(ach.IconPathAssetId))
                {
                    brokenId = ach.Id;
                    brokenDetails = $"IconPathAssetId: {(ulong)ach.IconPathAssetId}";
                    break;
                }

                // 3. Localization strings check
                if (TryGetBrokenLocale(ach, out string localeDetails))
                {
                    brokenId = ach.Id;
                    brokenDetails = localeDetails;
                    break;
                }

                // 4. Context prototypes check
                var ctx = ach.Context;
                if (ctx != null)
                {
                    if (IsBrokenPrototype(ctx.RewardPrototype))
                    {
                        brokenId = ach.Id;
                        brokenDetails = $"RewardPrototype: {ctx.RewardPrototype}";
                        break;
                    }

                    if (ctx.EventData != null)
                    {
                        var badData = ctx.EventData.FirstOrDefault(d => d != null && IsBrokenPrototype(d.Prototype));
                        if (badData != null)
                        {
                            brokenId = ach.Id;
                            brokenDetails = $"EventData.Prototype: {badData.Prototype}";
                            break;
                        }
                    }

                    if (ctx.EventContext != null)
                    {
                        var badCtx = ctx.EventContext.FirstOrDefault(c => c != null && IsBrokenPrototype(c.Prototype));
                        if (badCtx != null)
                        {
                            brokenId = ach.Id;
                            brokenDetails = $"EventContext.Prototype ({badCtx.ContextType}): {badCtx.Prototype}";
                            break;
                        }
                    }
                }
            }

            if (brokenId != 0)
            {
                NavigateToAchievement((int)brokenId);
                MessageBox.Show(
                    $"Broken link found in Achievement ID {brokenId}:\n{brokenDetails}",
                    "Search Broken Link",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show(
                    "No broken links found.",
                    "Search Broken Link",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
        }

        private static bool IsBrokenPrototype(long protoGuidVal)
        {
            if (protoGuidVal == 0) return false;
            var protoId = DataDirectory.Instance.GetPrototypeIdByGuid((PrototypeGuid)protoGuidVal);
            return protoId == PrototypeId.Invalid;
        }

        private static bool IsBrokenAsset(AssetId assetId)
        {
            ulong numericVal = (ulong)assetId;
            if (numericVal == 0) return false;
            return string.IsNullOrEmpty(assetId.GetName());
        }

        private static bool TryGetBrokenLocale(AchievementInfo ach, out string details)
        {
            const string missingMarker = "\u0001__MISSING__\u0001";

            var fields = new (string FieldName, LocaleStringId Value)[]
            {
                (nameof(ach.Name), ach.Name),
                (nameof(ach.InProgressStr), ach.InProgressStr),
                (nameof(ach.CompletedStr), ach.CompletedStr),
                (nameof(ach.RewardStr), ach.RewardStr),
                (nameof(ach.CategoryStr), ach.CategoryStr),
                (nameof(ach.SubCategoryStr), ach.SubCategoryStr),
            };

            foreach (var (fieldName, localeId) in fields)
            {
                if (localeId == LocaleStringId.Invalid) continue;

                string resolved = AchievementRepository.Instance.GetLocale(localeId, missingMarker);
                if (resolved == missingMarker)
                {
                    details = $"{fieldName}: {localeId}";
                    return true;
                }
            }

            details = null;
            return false;
        }

        private void OnAboutClicked(object sender, EventArgs e)
        {
            using var aboutForm = new AboutForm();
            aboutForm.ShowDialog(this);
        }

        private async void OnOpenGameFolderClicked(object sender, EventArgs e)
        {
            using FolderBrowserDialog dialog = new();
            dialog.Description = "Select the root game folder (Marvel Heroes)";
            dialog.UseDescriptionForTitle = true;

            // Use saved path if available
            if (!string.IsNullOrEmpty(AppConfig.GameFolderPath) && Directory.Exists(AppConfig.GameFolderPath))
            {
                dialog.SelectedPath = AppConfig.GameFolderPath;
            }

            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            string rootPath = dialog.SelectedPath;

            // Save path for future sessions
            AppConfig.GameFolderPath = dialog.SelectedPath;
            AppConfig.Save();

            await LoadGameDataAsync(rootPath);
        }

        public void ShowError(string text, string title = "Error")
        {
            TaskDialog.ShowDialog(this, new TaskDialogPage
            {
                Caption = title,
                Text = text,
                Icon = TaskDialogIcon.Error,
                Buttons = { TaskDialogButton.OK }
            });
        }

        private async Task LoadGameDataAsync(string rootPath)
        {
            // Build relative paths
            string sipPath = Path.Combine(rootPath, @"Data\Game\Calligraphy.sip");
            string upkFolder = Path.Combine(rootPath, @"UnrealEngine3\MarvelGame\CookedPCConsole");

            // Sanity checks
            if (!File.Exists(sipPath))
            {
                ShowError($"Calligraphy database file not found:\n{sipPath}");
                return;
            }

            if (!Directory.Exists(upkFolder))
            {
                ShowError($"UPK assets directory not found:\n{upkFolder}");
                return;
            }

            Cursor.Current = Cursors.WaitCursor;
            try
            {
                // 1. Load primary SIP database
                ShowProgress("Loading Calligraphy database...", 0, 100);
                UpdateDbStatus(GameDatabase.Initialize(sipPath));

                // 2. Filter target UPKs to prevent excessive memory usage
                ShowProgress("Searching UPK packages...", 10, 100);
                var targetUpks = new[]
                {
                    Path.Combine(upkFolder, "ICO__MarvelUIIcons_Achievements_SF.upk"),
                    Path.Combine(upkFolder, "ICO__MarvelUIIcons_SF.upk"),
                    Path.Combine(upkFolder, "ICO__SilverSurferIcons_SF.upk")
                }.Where(File.Exists).ToArray();

                if (targetUpks.Length == 0)
                {
                    MessageBox.Show("No target UPK icon packages found in the specified directory!", "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // 3. Preload UPK headers into memory
                ShowProgress("Preloading UPK icon packages...", 95, 100);
                await UpkRepository.Instance.PreloadPackagesAsync(targetUpks);

                // Refresh UI
                ShowProgress("Refreshing UI...", 99, 100);
                _achievementPropertyGrid.Refresh();

                int loadedObjects = UpkRepository.Instance.LoadedExportsCount;
                UpdateObjectsCounts(loadedObjects);
                HideProgress("Game data loaded successfully.");

                RefreshTreesAndRestoreSelection();
            }
            catch (Exception ex)
            {
                ShowError($"An error occurred while loading game assets:\n{ex.Message}", "Critical Error");
            }
            finally
            {
                Cursor.Current = Cursors.Default;
            }
        }

        private void OnLocaleMenuItemClicked(object sender, EventArgs e)
        {
            if (sender is not ToolStripMenuItem clickedItem || clickedItem.Tag is not GameLocale.LocaleInfo locale)
                return;

            // Uncheck all items and check the selected one
            foreach (var (_, menuItem) in _localeMenuItems)
            {
                menuItem.Checked = (menuItem == clickedItem);
            }

            // Apply locale to repository
            ChangeLanguage(locale);
        }

        private void ChangeLanguage(GameLocale.LocaleInfo locale)
        {
            AchievementRepository.Instance.CurrentLanguage = locale.Code;
            RefreshTreesAndRestoreSelection();
        }

        public void NavigateToAchievement(int achievementId)
        {
            var achievement = AchievementRepository.Instance.GetAchievement(achievementId);
            if (achievement == null) return;

            UpdateCategoryList();

            var targetSubCategoryId = achievement.SubCategoryStr;
            TreeNode targetCategoryNode = FindCategoryNodeById(_categoryTreeView.Nodes, targetSubCategoryId);

            if (targetCategoryNode != null)
            {
                _categoryTreeView.SelectedNode = targetCategoryNode;
                targetCategoryNode.EnsureVisible();

                LoadAchievementsForSubCategory(targetSubCategoryId);

                TreeNode targetAchNode = FindAchievementNodeById(_achievementsTreeView.Nodes, achievementId);
                if (targetAchNode != null)
                {
                    _achievementsTreeView.SelectedNode = targetAchNode;
                    targetAchNode.EnsureVisible();
                    _achievementsTreeView.Focus();
                }
            }
        }

        private void RefreshTreesAndRestoreSelection()
        {
            if (_achievementsTreeView.SelectedNode?.Tag is AchievementInfo selectedAchievement)
            {
                NavigateToAchievement((int)selectedAchievement.Id);
                return;
            }

            LocaleStringId? targetSubCategoryId = (_categoryTreeView.SelectedNode?.Tag as CategoryNode)?.Id;

            UpdateCategoryList();

            if (targetSubCategoryId.HasValue)
            {
                TreeNode targetCategoryNode = FindCategoryNodeById(_categoryTreeView.Nodes, targetSubCategoryId.Value);
                if (targetCategoryNode != null)
                {
                    _categoryTreeView.SelectedNode = targetCategoryNode;
                    targetCategoryNode.EnsureVisible();
                    LoadAchievementsForSubCategory(targetSubCategoryId.Value);
                }
            }
        }

        // Helper to find a category node by Tag ID in tree
        private static TreeNode FindCategoryNodeById(TreeNodeCollection nodes, LocaleStringId categoryId)
        {
            foreach (TreeNode node in nodes)
            {
                if (node.Tag is CategoryNode cat && cat.Id == categoryId)
                    return node;

                TreeNode child = FindCategoryNodeById(node.Nodes, categoryId);
                if (child != null)
                    return child;
            }

            return null;
        }

        /// <summary>
        /// Recursively searches for an achievement node by ID across all tree levels.
        /// </summary>
        private static TreeNode FindAchievementNodeById(TreeNodeCollection nodes, int achievementId)
        {
            foreach (TreeNode node in nodes)
            {
                if (node.Tag is AchievementInfo ach && ach.Id == achievementId)
                {
                    return node;
                }

                // Recursively check child nodes (for grouped/nested achievements)
                if (node.Nodes.Count > 0)
                {
                    TreeNode childMatch = FindAchievementNodeById(node.Nodes, achievementId);
                    if (childMatch != null)
                    {
                        return childMatch;
                    }
                }
            }

            return null;
        }

        private TableLayoutPanel BuildLayersSidebar()
        {
            var layersSidebar = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            layersSidebar.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            layersSidebar.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

            var infoGroup = new GroupBox
            {
                Text = "InfoMap",
                Dock = DockStyle.Left,
                Width = 165,
            };
            _infoLayersBox = new LayerListBox();
            _infoLayersBox.ItemCheckChanging += OnLayersChanging;
            _infoLayersBox.ItemCheckChanged += OnLayerCheckChanged;
            infoGroup.Controls.Add(_infoLayersBox);

            var stringGroup = new GroupBox
            {
                Text = "StringMap",
                Dock = DockStyle.Left,
                Width = 165,
            };
            _stringLayersBox = new LayerListBox();
            _stringLayersBox.ItemCheckChanged += OnLayerCheckChanged;
            _stringLayersBox.ItemCheckChanging += OnLayersChanging;
            stringGroup.Controls.Add(_stringLayersBox);

            layersSidebar.Controls.Add(infoGroup, 0, 0);
            layersSidebar.Controls.Add(stringGroup, 0, 1);

            return layersSidebar;
        }

        private void OnLayersChanging(object sender, LayerItemCheckEventArgs e)
        {
            if (!ConfirmDiscardUnsavedChanges())
            {
                e.Cancel = true;
            }
        }

        private bool ConfirmDiscardUnsavedChanges()
        {
            bool isInfoDirty = AchievementRepository.Instance.IsInfoDirty;
            bool isStringDirty = AchievementRepository.Instance.IsStringDirty;

            // If nothing is modified, allow action immediately
            if (!isInfoDirty && !isStringDirty)
                return true;

            // Build clear detailed warning depending on what was edited
            string details = (isInfoDirty, isStringDirty) switch
            {
                (true, true) => "InfoMap and StringMap",
                (true, false) => "InfoMap",
                (false, true) => "StringMap",
                _ => string.Empty
            };

            string message = $"Unsaved changes in {details} will be lost.\n\n" +
                              "Do you want to proceed?";

            var result = TaskDialog.ShowDialog(this, new TaskDialogPage
            {
                Caption = "Unsaved Changes Warning",
                Text = message,
                Icon = TaskDialogIcon.Warning,
                Buttons = { TaskDialogButton.Yes, TaskDialogButton.No }
            });

            return result == TaskDialogButton.Yes;
        }

        private void InitializeRightInspectorPanel()
        {
            // 1. Icon Preview Header Panel
            _iconHeaderPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56, // Padding around 40x40 icon
                BackColor = Theme.ItemSelectedBg,
                Padding = new Padding(8)
            };

            _picIconPreview = new PictureBox
            {
                Size = new Size(40, 40),
                Location = new Point(8, 8),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent
            };

            _achievTitle = new Label
            {
                Location = new Point(56, 8),
                Size = new Size(_iconHeaderPanel.Width - 64, 40),
                Font = new Font(SystemFonts.DefaultFont.FontFamily, 9.5f, FontStyle.Bold),
                ForeColor = Color.White,
                Text = "Title",
                TextAlign = ContentAlignment.MiddleLeft,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            _iconHeaderPanel.Controls.Add(_picIconPreview);
            _iconHeaderPanel.Controls.Add(_achievTitle);

            // 2. PropertyGrid Setup
            _achievementPropertyGrid = new PropertyGrid
            {
                Dock = DockStyle.Fill,
                PropertySort = PropertySort.Categorized,
                ToolbarVisible = true,
                HelpVisible = true,
                ViewBackColor = SystemColors.Window,
                ViewForeColor = SystemColors.WindowText,
                DisabledItemForeColor = SystemColors.ControlText,
                HelpBackColor = Theme.ItemSelectedBg,
                HelpForeColor = Theme.TextSelected,
                HelpBorderColor = SystemColors.ActiveBorder,
                SelectedItemWithFocusBackColor = Theme.ItemSelectedBg,
                SelectedItemWithFocusForeColor = Theme.TextSelected,
            };

            _achievementPropertyGrid.PropertyValueChanged += OnAchievementPropertyValueChanged;

            // 3. SplitContainer Setup
            _rightSplitContainer = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                BorderStyle = BorderStyle.None,
                SplitterWidth = 4
            };

            _rightInspectorPanel.Controls.Clear();

            _achievementsTreeView.Dock = DockStyle.Fill;
            _rightSplitContainer.Panel1.Controls.Add(_achievementsTreeView);

            // Order matters: Add Fill first, then Top panel to prevent overlap
            _rightSplitContainer.Panel2.Controls.Add(_achievementPropertyGrid);
            _rightSplitContainer.Panel2.Controls.Add(_iconHeaderPanel);

            _rightInspectorPanel.Controls.Add(_rightSplitContainer);

            _rightSplitContainer.SplitterDistance = (int)(_rightInspectorPanel.Width * 0.4);

            _achievementsTreeView.AfterSelect += OnAchievementsTreeViewSelected;
        }

        private async Task UpdateIconPreviewAsync(AchievementInfo achInfo)
        {
            _picIconPreview.Image = UpkRepository.Instance.GetBlankIcon();

            if (achInfo == null || string.IsNullOrEmpty(achInfo.IconPathAssetId.GetName()))
                return;

            Image iconImage = await UpkRepository.Instance.GetIconImageAsync(achInfo.IconPathAssetId);

            if (_achievementsTreeView.SelectedNode?.Tag == achInfo)
            {
                _picIconPreview.Image = iconImage;
            }
        }

        /// <summary>
        /// When an achievement node is selected, passes its object to the PropertyGrid.
        /// </summary>
        private async void OnAchievementsTreeViewSelected(object sender, TreeViewEventArgs e)
        {
            if (e.Node?.Tag is AchievementInfo achInfo)
            {
                _achievementPropertyGrid.SelectedObject = null;
                _achievementPropertyGrid.SelectedObject = achInfo;
                _achievTitle.Text = AchievementRepository.Instance.GetLocale(achInfo.Name);
                _achievementPropertyGrid.ExpandAllGridItems();

                await UpdateIconPreviewAsync(achInfo);
            }
            else
            {
                _achievementPropertyGrid.SelectedObject = null;
                _picIconPreview.Image = UpkRepository.Instance.GetBlankIcon();
            }
        }

        /// <summary>
        /// Triggered when a property value is changed in the PropertyGrid.
        /// Updates the corresponding tree node to reflect the change.
        /// </summary>
        private async void OnAchievementPropertyValueChanged(object s, PropertyValueChangedEventArgs e)
        {
            var achInfo = _achievementsTreeView.SelectedNode?.Tag as AchievementInfo;
            string propertyName = e.ChangedItem.PropertyDescriptor.Name;

            bool isCategoryProperty = propertyName == nameof(AchievementInfo.CategoryStr) ||
                                      propertyName == nameof(AchievementInfo.SubCategoryStr);

            bool requiresTreeRefresh = isCategoryProperty;

            if (achInfo != null && propertyName == nameof(AchievementInfo.Name))
            {
                string displayName = AchievementRepository.Instance.GetLocale(achInfo.Name);
                _achievementsTreeView.SelectedNode.Text = string.IsNullOrEmpty(displayName)
                    ? $"[{achInfo.Id}]"
                    : $"{displayName} [{achInfo.Id}]";
            }

            if (!Equals(e.OldValue, e.ChangedItem.Value))
            {
                _saveChanges.Enabled = true;
                AchievementRepository.Instance.RebuildIndexes();
                AchievementRepository.Instance.IsInfoDirty = true;

                if (achInfo != null && propertyName == nameof(AchievementInfo.IconPathAssetId))
                {
                    await UpdateIconPreviewAsync(achInfo);
                }

                if (isCategoryProperty || propertyName == nameof(AchievementInfo.ParentId))
                {
                    requiresTreeRefresh = true;
                }
            }

            if (requiresTreeRefresh) RefreshTreesAndRestoreSelection();

            _saveChanges.Enabled = AchievementRepository.Instance.IsInfoDirty || AchievementRepository.Instance.IsStringDirty;
            _achievementsTreeView.Invalidate();
        }

        private void OnCategoryTreeNodeSelected(object sender, TreeViewEventArgs e)
        {
            if (e.Node == null || e.Node.Tag == null) return;

            var selectedId = e.Node.Tag;

            if (e.Node.Parent != null && selectedId is CategoryNode node)
            {
                LoadAchievementsForSubCategory(node.Id);
            }
        }

        private void LoadAchievementsForSubCategory(LocaleStringId id)
        {
            _achievementsTreeView.BeginUpdate();
            _achievementsTreeView.Nodes.Clear();

            var achievementNodes = AchievementRepository.Instance.GetAchievementsForSubCategory(id);

            foreach (var achNodeData in achievementNodes)
            {
                var treeNode = CreateTreeNodeRecursive(achNodeData);
                _achievementsTreeView.Nodes.Add(treeNode);
            }

            _achievementsTreeView.EndUpdate();
        }

        private TreeNode CreateTreeNodeRecursive(AchievementNode achNodeData)
        {
            var info = achNodeData.Info;

            string nodeText = string.IsNullOrEmpty(achNodeData.DisplayName)
                ? $"[{info.Id}]"
                : $"{achNodeData.DisplayName} [{info.Id}]";

            var treeNode = new TreeNode(nodeText)
            {
                Tag = info
            };

            foreach (var childData in achNodeData.Children)
            {
                var childTreeNode = CreateTreeNodeRecursive(childData);
                treeNode.Nodes.Add(childTreeNode);
            }

            return treeNode;
        }

        private void OnLayerCheckChanged(object sender, EventArgs e)
        {
            var activeInfoFiles = _infoLayersBox.Items.Cast<LayerItem>()
                .Where(i => i.IsChecked && !i.IsNew)
                .Select(i => i.FileName);

            var activeStringFiles = _stringLayersBox.Items.Cast<LayerItem>()
                .Where(i => i.IsChecked && !i.IsNew)
                .Select(i => i.FileName);

            AchievementRepository.Instance.ReloadLayers(activeInfoFiles, activeStringFiles);
            OnLocalesLoaded(AchievementRepository.Instance.AvailableLocales);
            RefreshTreesAndRestoreSelection();

            int loadedAchievements = AchievementRepository.Instance.AllAchievements.Count;
            UpdateAchievCounts(loadedAchievements);
            HideProgress("Achievements loaded successfully.");

            _saveChanges.Enabled = false;
        }

        private void OnSaveClicked(object sender, EventArgs e)
        {
            string targetInfoPath = _infoLayersBox.ActiveLayer.FileName;
            string targetStringPath = _stringLayersBox.ActiveLayer.FileName;

            var activeInfoFiles = _infoLayersBox.Items.Cast<LayerItem>()
                .Where(i => i.IsChecked && !i.IsNew)
                .Select(i => i.FileName);

            var activeStringFiles = _stringLayersBox.Items.Cast<LayerItem>()
                .Where(i => i.IsChecked && !i.IsNew)
                .Select(i => i.FileName);

            // 1. Generate the report
            var report = AchievementRepository.Instance.GenerateSaveReport(
                targetInfoPath,
                targetStringPath,
                activeInfoFiles,
                activeStringFiles);

            // 2. Open confirmation window
            using var saveDlg = new SavePatchForm(report);
            if (saveDlg.ShowDialog(this) == DialogResult.OK)
            {
                // Update report paths in case user modified them in the textbox
                report.TargetInfoFilePath = saveDlg.FinalInfoPath;
                report.TargetStringFilePath = saveDlg.FinalStringPath;

                // 3. Execute save
                AchievementRepository.Instance.ExecuteSave(report);

                LoadFilesFromFolder(_folderPath);
                _saveChanges.Enabled = false;
            }
        }

        private void OnLocalesLoaded(IReadOnlySet<string> availableLocales)
        {
            foreach (var (info, menuItem) in _localeMenuItems)
            {
                menuItem.Enabled = availableLocales.Contains(info.Code);
            }
        }

        private void UpdateCategoryList()
        {
            _categoryTreeView.BeginUpdate();
            _categoryTreeView.Nodes.Clear();

            var categories = AchievementRepository.Instance.GetCategoriesWithSubcategories();

            foreach (var cat in categories)
            {
                var catNode = new TreeNode(cat.Name)
                {
                    Tag = cat
                };

                foreach (var sub in cat.SubCategories)
                {
                    var subNode = new TreeNode(sub.Name)
                    {
                        Tag = sub
                    };

                    catNode.Nodes.Add(subNode);
                }

                _categoryTreeView.Nodes.Add(catNode);
            }

            _categoryTreeView.EndUpdate();
        }

        private void OnOpenAchievementsClicked(object sender, EventArgs e)
        {
            using var dialog = new OpenFileDialog
            {
                FileName = "AchievementInfoMap.json",
                Filter = "Achievement Info Map|AchievementInfoMap.json|All files (*.*)|*.*",
                Multiselect = false,
                CheckFileExists = true
            };

            if (!string.IsNullOrEmpty(AppConfig.AchievFolderPath) && Directory.Exists(AppConfig.AchievFolderPath))
            {
                dialog.FileName = Path.Combine(AppConfig.AchievFolderPath, dialog.FileName);
            }

            if (dialog.ShowDialog() == DialogResult.OK)
            {
                string filePath = dialog.FileName;
                string folderPath = Path.GetDirectoryName(filePath);

                if (!string.IsNullOrEmpty(folderPath))
                {
                    _folderPath = folderPath;
                    LoadFilesFromFolder(folderPath);
                    AppConfig.AchievFolderPath = folderPath;
                    AppConfig.Save();
                }
            }
        }

        private void LoadFilesFromFolder(string path)
        {
            ShowProgress("Loading Achievements...", 0, 100);

            var infoState = _infoLayersBox.Items.Cast<LayerItem>()
                .ToDictionary(
                    x => x.FileName,
                    x => (x.IsChecked, IsActive: _infoLayersBox.ActiveLayer == x),
                    StringComparer.OrdinalIgnoreCase);

            var stringState = _stringLayersBox.Items.Cast<LayerItem>()
                .ToDictionary(
                    x => x.FileName,
                    x => (x.IsChecked, IsActive: _stringLayersBox.ActiveLayer == x),
                    StringComparer.OrdinalIgnoreCase);      

            _infoLayersBox.Items.Clear();
            _stringLayersBox.Items.Clear();

            var searchPaths = new[] { path, Path.Combine(path, "Off") };

            int numInfo = 0;
            int numString = 0;

            foreach (var currentPath in searchPaths)
            {
                if (!Directory.Exists(currentPath)) continue;

                bool isOffFolder = currentPath.EndsWith("Off", StringComparison.OrdinalIgnoreCase);
                var files = Directory.GetFiles(currentPath, "*.json", SearchOption.TopDirectoryOnly);

                foreach (var filePath in files)
                {
                    string fileName = Path.GetFileNameWithoutExtension(filePath);

                    if (fileName.StartsWith("AchievementInfoMap", StringComparison.OrdinalIgnoreCase))
                    {
                        string cleanName = CleanLayerName(fileName, "AchievementInfoMap");

                        bool hasState = infoState.TryGetValue(filePath, out var state);
                        bool isChecked = hasState ? state.IsChecked : !isOffFolder;

                        var item = new LayerItem
                        {
                            DisplayName = isOffFolder ? $"[Off] {cleanName}" : cleanName,
                            FileName = filePath,
                            IsChecked = isChecked,
                            IsBase = cleanName == "[Base]"
                        };

                        _infoLayersBox.Items.Add(item);

                        if (hasState && state.IsActive)
                            _infoLayersBox.SetActiveLayer(item);

                        numInfo++;
                    }
                    else if (fileName.StartsWith("AchievementStringMap", StringComparison.OrdinalIgnoreCase))
                    {
                        string cleanName = CleanLayerName(fileName, "AchievementStringMap");

                        bool hasState = stringState.TryGetValue(filePath, out var state);
                        bool isChecked = hasState ? state.IsChecked : !isOffFolder;

                        var item = new LayerItem
                        {
                            DisplayName = isOffFolder ? $"[Off] {cleanName}" : cleanName,
                            FileName = filePath,
                            IsChecked = isChecked,
                            IsBase = cleanName == "[Base]"
                        };

                        _stringLayersBox.Items.Add(item);

                        if (hasState && state.IsActive)
                            _stringLayersBox.SetActiveLayer(item);

                        numString++;
                    }
                }
            }

            // Append virtual [New] layer placeholder to InfoLayersBox and make it active by default
            var newInfoItem = new LayerItem
            {
                DisplayName = "[New]",
                FileName = Path.Combine(_folderPath, $"AchievementInfoMap_{numInfo:D2}_New.json"),
                IsNew = true
            };
            _infoLayersBox.Items.Add(newInfoItem);

            if (_infoLayersBox.ActiveLayer == null)
                _infoLayersBox.SetActiveLayer(newInfoItem);

            // Append virtual [New] layer placeholder to StringLayersBox and make it active by default
            var newStringItem = new LayerItem
            {
                DisplayName = "[New]",
                FileName = Path.Combine(_folderPath, $"AchievementStringMap_{numString:D2}_New.json"),
                IsNew = true
            };
            _stringLayersBox.Items.Add(newStringItem);

            if (_stringLayersBox.ActiveLayer == null)
                _stringLayersBox.SetActiveLayer(newStringItem);

            ShowProgress("Loading Achievements...", 50);
            OnLayerCheckChanged(this, EventArgs.Empty);
        }

        private static string CleanLayerName(string fileName, string prefix)
        {
            string name = fileName[prefix.Length..].TrimStart('_', ' ');
            return string.IsNullOrWhiteSpace(name) ? "[Base]" : name;
        }
    }
}