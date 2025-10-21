using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace FileConverterApp
{
    public partial class Form1 : Form
    {
        private FileSystemWatcher _watcher;
        private bool _isRunning = false;
        private string _sourceDir = "";
        private string _destDir = "";
        private string _fromExt = "";
        private string _toExt = "";

        private void Cmb_Leave(object sender, EventArgs e)
        {
            SaveSettings(); // Сохраняем историю сразу после ввода
        }

        public Form1()
        {
            InitializeComponent();
            LoadSettings();
            UpdateButtonState();

            // Иконка ВСЕГДА видна в трее
            notifyIcon1.Visible = true;

            cmbFromExt.Leave += Cmb_Leave;
            cmbToExt.Leave += Cmb_Leave;
        }

        private void LoadSettings()
        {
            txtSourceFolder.Text = Properties.Settings.Default.SourceFolder;
            txtDestFolder.Text = Properties.Settings.Default.DestFolder;
            cmbFromExt.Text = Properties.Settings.Default.FromExtension;
            cmbToExt.Text = Properties.Settings.Default.ToExtension;

            checkBox2.Checked = Properties.Settings.Default.SaveStateEnabled;


            LoadComboBoxHistory(cmbFromExt, Properties.Settings.Default.RecentFromExts);
            LoadComboBoxHistory(cmbToExt, Properties.Settings.Default.RecentToExts);
        }

        private void SaveSettings()
        {
            Properties.Settings.Default.SourceFolder = txtSourceFolder.Text;
            Properties.Settings.Default.DestFolder = txtDestFolder.Text;
            Properties.Settings.Default.FromExtension = cmbFromExt.Text;
            Properties.Settings.Default.ToExtension = cmbToExt.Text;

            Properties.Settings.Default.SaveStateEnabled = checkBox2.Checked;


            Properties.Settings.Default.RecentFromExts = SaveComboBoxHistory(cmbFromExt);
            Properties.Settings.Default.RecentToExts = SaveComboBoxHistory(cmbToExt);

            Properties.Settings.Default.Save();
        }

        private void LoadComboBoxHistory(ComboBox cb, string historyString)
        {
            cb.Items.Clear();
            if (!string.IsNullOrEmpty(historyString))
            {
                var items = historyString.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                                         .Select(s => s.Trim())
                                         .Where(s => !string.IsNullOrEmpty(s))
                                         .Distinct()
                                         .ToArray();
                cb.Items.AddRange(items);
            }
            else
            {
                cb.Items.AddRange(new string[] { ".txt", ".pdf", ".csv", ".kbn" });
            }
        }

        private string SaveComboBoxHistory(ComboBox cb)
        {
            var currentHistory = (cb == cmbFromExt)
                ? Properties.Settings.Default.RecentFromExts
                : Properties.Settings.Default.RecentToExts;

            var historyList = new List<string>();

            if (!string.IsNullOrEmpty(currentHistory))
            {
                historyList = currentHistory.Split(';')
                                            .Select(s => s.Trim())
                                            .Where(s => !string.IsNullOrEmpty(s))
                                            .Distinct()
                                            .ToList();
            }

            var currentText = cb.Text.Trim();
            if (!string.IsNullOrEmpty(currentText))
            {
                if (currentText.StartsWith(".")) currentText = currentText.Substring(1);
                var formatted = "." + currentText;
                if (!historyList.Contains(formatted))
                    historyList.Add(formatted);
            }

            int count = historyList.Count;
            var recent = count <= 20
                ? historyList
                : historyList.Skip(count - 20).ToList();

            return string.Join(";", recent);
        }

        private void btnBrowseSource_Click_1(object sender, EventArgs e)
        {
            using (var fbd = new FolderBrowserDialog())
            {
                if (fbd.ShowDialog() == DialogResult.OK)
                {
                    txtSourceFolder.Text = fbd.SelectedPath;
                    SaveSettings();
                }
            }
        }

        private void btnBrowseDest_Click_1(object sender, EventArgs e)
        {
            using (var fbd = new FolderBrowserDialog())
            {
                if (fbd.ShowDialog() == DialogResult.OK)
                {
                    txtDestFolder.Text = fbd.SelectedPath;
                    SaveSettings();
                }
            }
        }

        private void UpdateButtonState()
        {
            btnConvert.BackColor = _isRunning ? System.Drawing.Color.Red : System.Drawing.Color.Green;
            btnConvert.Text = _isRunning ? "Остановить" : "Запустить";
        }

        private void LogMessage(string message)
        {
            if (listBoxLog.InvokeRequired)
            {
                listBoxLog.Invoke(new Action<string>(LogMessage), message);
            }
            else
            {
                listBoxLog.Items.Add($"[{DateTime.Now:HH:mm:ss}] {message}");
                if (listBoxLog.Items.Count > 0)
                {
                    listBoxLog.SelectedIndex = listBoxLog.Items.Count - 1;
                    listBoxLog.ClearSelected();
                }
            }
        }

        private void btnConvert_Click_1(object sender, EventArgs e)
        {
            if (_isRunning)
                StopWatcher();
            else
                StartWatcher();
        }

        private void StartWatcher()
        {
            string sourceDir = txtSourceFolder.Text.Trim();
            string destDir = txtDestFolder.Text.Trim();
            string fromExt = cmbFromExt.Text.Trim();
            string toExt = cmbToExt.Text.Trim();

            if (string.IsNullOrEmpty(sourceDir) || string.IsNullOrEmpty(destDir))
            {
                MessageBox.Show("Укажите исходную и целевую папки.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (string.IsNullOrEmpty(fromExt) || string.IsNullOrEmpty(toExt))
            {
                MessageBox.Show("Укажите расширения «из» и «в».", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!fromExt.StartsWith(".")) fromExt = "." + fromExt;
            if (!toExt.StartsWith(".")) toExt = "." + toExt;

            if (!Directory.Exists(sourceDir))
            {
                MessageBox.Show("Исходная папка не существует.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!Directory.Exists(destDir))
            {
                MessageBox.Show("Целевая папка не существует.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            Directory.CreateDirectory(destDir);
            SaveSettings();

            _sourceDir = sourceDir;
            _destDir = destDir;
            _fromExt = fromExt;
            _toExt = toExt;

            StopWatcher();

            _watcher = new FileSystemWatcher
            {
                Path = _sourceDir,
                Filter = "*" + _fromExt,
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.CreationTime
            };
            _watcher.Created += OnFileCreated;
            _watcher.EnableRaisingEvents = true;

            _isRunning = true;

            Properties.Settings.Default.WasRunning = true;
            Properties.Settings.Default.Save();

            UpdateButtonState();
            LogMessage($"Наблюдение запущено: {_sourceDir} → {_destDir} ({_fromExt} → {_toExt})");

            ProcessExistingFiles();
        }

        private void StopWatcher()
        {
            _watcher?.Dispose();
            _watcher = null;
            _isRunning = false;

            Properties.Settings.Default.WasRunning = false;
            Properties.Settings.Default.Save();

            UpdateButtonState();
            LogMessage("Наблюдение остановлено.");
        }

        private void OnFileCreated(object sender, FileSystemEventArgs e)
        {
            Thread.Sleep(500);
            if (e.ChangeType == WatcherChangeTypes.Created && File.Exists(e.FullPath))
            {
                ProcessFile(e.FullPath);
            }
        }

        private void ProcessExistingFiles()
        {
            try
            {
                var files = Directory.GetFiles(_sourceDir, "*" + _fromExt, SearchOption.AllDirectories);
                LogMessage($"Обнаружено существующих файлов: {files.Length}");
                foreach (string filePath in files)
                {
                    if (File.Exists(filePath))
                        ProcessFile(filePath);
                }
            }
            catch (Exception ex)
            {
                LogMessage($"Ошибка при обработке существующих файлов: {ex.Message}");
            }
        }

        private void ProcessFile(string filePath)
        {
            try
            {
                string rel = filePath.Substring(_sourceDir.Length).TrimStart(Path.DirectorySeparatorChar);
                string destSub = Path.Combine(_destDir, Path.GetDirectoryName(rel));
                string newFile = Path.Combine(destSub, Path.GetFileNameWithoutExtension(filePath) + _toExt);

                Directory.CreateDirectory(destSub);

                if (File.Exists(newFile))
                {
                    File.Delete(newFile);
                    LogMessage($"Удалён существующий файл: {newFile}");
                }

                if (checkBox1.Checked)
                {
                    File.Copy(filePath, newFile);
                    LogMessage($"Скопирован: {rel} → {Path.GetFileName(newFile)}");
                }
                else
                {
                    File.Move(filePath, newFile);
                    LogMessage($"Перемещён: {rel} → {Path.GetFileName(newFile)}");
                }
            }
            catch (Exception ex)
            {
                LogMessage($"Ошибка обработки файла {filePath}: {ex.Message}");
            }
        }

        private void btnSaveLog_Click_1(object sender, EventArgs e)
        {
            if (listBoxLog.Items.Count == 0) return;
            using (var sfd = new SaveFileDialog { Filter = "Текстовые файлы (*.txt)|*.txt", FileName = $"log_{DateTime.Now:yyyyMMdd_HHmmss}.txt" })
            {
                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        File.WriteAllLines(sfd.FileName, listBoxLog.Items.Cast<string>());
                        MessageBox.Show("Лог сохранён.");
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Ошибка: {ex.Message}");
                    }
                }
            }
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            SaveSettings();

            if (e.CloseReason == CloseReason.UserClosing)
            {
                this.Hide();
                if (_isRunning)
                {
                    notifyIcon1.ShowBalloonTip(1000, "Фон", "Программа работает в фоне.", ToolTipIcon.Info);
                }
                e.Cancel = true; // ← Не закрывать приложение!
            }
        }

        private void notifyIcon1_MouseDoubleClick_1(object sender, MouseEventArgs e)
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        private void openToolStripMenuItem_Click(object sender, EventArgs e)
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
        }

        private void startToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (_isRunning) return;

            string sourceDir = txtSourceFolder.Text.Trim();
            string destDir = txtDestFolder.Text.Trim();
            string fromExt = cmbFromExt.Text.Trim();
            string toExt = cmbToExt.Text.Trim();

            if (string.IsNullOrEmpty(sourceDir) || string.IsNullOrEmpty(destDir) ||
                string.IsNullOrEmpty(fromExt) || string.IsNullOrEmpty(toExt))
            {
                MessageBox.Show("Заполните все поля перед запуском.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Show();
                WindowState = FormWindowState.Normal;
                Activate();
                return;
            }

            StartWatcher();
        }
        
        private void exitToolStripMenuItem_Click(object sender, EventArgs e)
        {
            SaveSettings();
            StopWatcher();
            notifyIcon1.Visible = false;
            Application.Exit();
        }

        private void btnClearHistory_Click(object sender, EventArgs e)
        {
            var result = MessageBox.Show(
                "Вы уверены, что хотите очистить историю расширений?",
                "Подтверждение",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (result == DialogResult.Yes)
            {
                Properties.Settings.Default.RecentFromExts = "";
                Properties.Settings.Default.RecentToExts = "";
                Properties.Settings.Default.Save();

                LoadComboBoxHistory(cmbFromExt, "");
                LoadComboBoxHistory(cmbToExt, "");

                MessageBox.Show("История расширений очищена.", "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void button1_Click(object sender, EventArgs e)
        {
            var result = MessageBox.Show(
                "Очистить всю историю логов?",
                "Подтверждение",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (result == DialogResult.Yes)
            {
                listBoxLog.Items.Clear();
                LogMessage("Лог очищен.");
            }
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            if (Properties.Settings.Default.SaveStateEnabled &&
                    Properties.Settings.Default.WasRunning)
            {
                // Пробуем запустить сразу
                try
                {
                    StartWatcher();
                    LogMessage("Автоматический запуск после перезапуска программы.");
                }
                catch (Exception ex)
                {
                    LogMessage($"Не удалось автозапустить: {ex.Message}");
                }
            }
        }
        private void startWorkToolStripMenuItem_Click(object sender, EventArgs e)
        {
            // Поведение как при нажатии на кнопку "Запустить"
            if (!_isRunning)
            {
                StartWatcher(); // ← точно как в btnConvert
            }
            else
            {
                notifyIcon1.ShowBalloonTip(1000, "Уже запущено", "Конвертация уже активна.", ToolTipIcon.Info);
            }
        }
        private void stopWorkToolStripMenuItem_Click(object sender, EventArgs e)
        {
            // Поведение как при нажатии на кнопку "Остановить"
            if (_isRunning)
            {
                StopWatcher(); // ← точно как в btnConvert
                notifyIcon1.ShowBalloonTip(1000, "Остановлено", "Конвертация приостановлена.", ToolTipIcon.Info);
            }
            else
            {
                notifyIcon1.ShowBalloonTip(1000, "Не запущено", "Конвертация не активна.", ToolTipIcon.Info);
            }
        }
        private void UpdateTrayMenu()
        {
            startWorkToolStripMenuItem.Visible = !_isRunning;
            stopWorkToolStripMenuItem.Visible = _isRunning;
        }
        // Стандартные обработчики (можно оставить как заглушки)
        private void listBoxLog_SelectedIndexChanged(object sender, EventArgs e) { }
        private void cmbToExt_SelectedIndexChanged(object sender, EventArgs e) { }
        private void txtDestFolder_TextChanged(object sender, EventArgs e) { }
        private void label2_Click(object sender, EventArgs e) { }
        private void contextMenuStripTray_Opening(object sender, System.ComponentModel.CancelEventArgs e) { }
    }
}