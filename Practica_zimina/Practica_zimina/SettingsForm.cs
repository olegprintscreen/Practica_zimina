using System;
using System.Windows.Forms;

namespace Practica_zimina
{
    /// <summary>
    /// Форма настроек приложения (задание 01 УП.02).
    /// Здесь задаются хост, логин и пароль учётной записи СУБД,
    /// а также время блокировки при бездействии (задание 04).
    /// </summary>
    public partial class SettingsForm : Form
    {
        public SettingsForm()
        {
            InitializeComponent();
            LoadSettings();
        }

        /// <summary>Показывает текущие настройки в полях формы.</summary>
        private void LoadSettings()
        {
            txtHost.Text = AppSettings.Host;
            txtPort.Text = AppSettings.Port.ToString();
            txtDbUser.Text = AppSettings.DbUser;
            txtDbPassword.Text = AppSettings.DbPassword;
            txtDbName.Text = AppSettings.DbName;
            numTimeout.Value = Math.Max(numTimeout.Minimum,
                Math.Min(numTimeout.Maximum, AppSettings.IdleTimeoutSeconds));
        }

        /// <summary>Переносит значения из полей в настройки (без сохранения).</summary>
        private bool ApplyFields()
        {
            if (string.IsNullOrWhiteSpace(txtHost.Text))
            {
                MessageBox.Show("Укажите адрес хоста!", "Настройки", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            int port;
            if (!int.TryParse(txtPort.Text, out port) || port <= 0 || port > 65535)
            {
                MessageBox.Show("Порт должен быть числом от 1 до 65535!", "Настройки",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            if (string.IsNullOrWhiteSpace(txtDbUser.Text))
            {
                MessageBox.Show("Укажите логин учётной записи!", "Настройки",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            AppSettings.Host = txtHost.Text.Trim();
            AppSettings.Port = port;
            AppSettings.DbUser = txtDbUser.Text.Trim();
            AppSettings.DbPassword = txtDbPassword.Text;
            AppSettings.DbName = string.IsNullOrWhiteSpace(txtDbName.Text)
                ? "shopdb" : txtDbName.Text.Trim();
            AppSettings.IdleTimeoutSeconds = (int)numTimeout.Value;
            // Пользователь осознанно задал таймут — с этого момента
            // значение из формы имеет приоритет над App.config.
            AppSettings.IdleTimeoutSetByUser = true;

            return true;
        }

        /// <summary>Проверка подключения к базе по введённым данным.</summary>
        private void btnTest_Click(object sender, EventArgs e)
        {
            if (!ApplyFields()) return;

            string error;
            if (!DbInitializer.CanConnect(out error))
            {
                lblStatus.ForeColor = System.Drawing.Color.Firebrick;
                lblStatus.Text = "Не удалось подключиться: " + error;
                MessageBox.Show("Не удалось подключиться к базе данных.\n" + error,
                    "Проверка подключения", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            lblStatus.ForeColor = System.Drawing.Color.ForestGreen;
            lblStatus.Text = "Подключение выполнено успешно.";
            MessageBox.Show("Подключение к базе данных выполнено успешно!",
                "Проверка подключения", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        /// <summary>Сохранение настроек (они сохранятся при следующих запусках).</summary>
        private void btnSave_Click(object sender, EventArgs e)
        {
            if (!ApplyFields()) return;

            try
            {
                AppSettings.Save();
                MessageBox.Show("Настройки сохранены.", "Настройки",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Настройки", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }
    }
}
