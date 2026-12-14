using System;
using System.Data;
using System.Windows.Forms;
using MySql.Data.MySqlClient;

namespace Practica_zimina


{
    public partial class Authorization : Form
    {
        string connectionString = DbConfig.ConnectionString;

        // Счётчик неудачных попыток входа
        private int _failedAttempts = 0;

        // Кнопка проверки механизма блокировки (10 секунд).
        private Button btnTestLock;

        // Максимум попыток до перехода на форму «Капча»
        private const int MaxAttempts = 3;

        // Сообщение об ошибке входа по техническому заданию
        private const string WrongCredentialsMessage =
            "Вы ввели неверный логин или пароль. Пожалуйста, проверьте ещё раз введенные данные";

        public Authorization()
        {
            InitializeComponent();
            txtPassword.UseSystemPasswordChar = true;

            // Ограничения длины по техническому заданию:
            // логин — от 4 до 32 символов, пароль — от 8 до 64
            txtLogin.MaxLength = 32;
            txtPassword.MaxLength = 64;

            // Кнопка проверки: запускает отсчёт с порогом 10 секунд,
            // чтобы механизм блокировки можно было проверить, не ожидая.
            btnTestLock = new Button();
            btnTestLock.Location = new System.Drawing.Point(214, 405);
            btnTestLock.Size = new System.Drawing.Size(140, 24);
            btnTestLock.Text = "Проверка блокировки";
            btnTestLock.Click += btnTestLock_Click;
            Controls.Add(btnTestLock);
        }

        /// <summary>
        /// Проверка механизма блокировки: запускает отсчёт бездействия
        /// с порогом 10 секунд, чтобы результат был виден сразу.
        /// </summary>
        private void btnTestLock_Click(object sender, EventArgs e)
        {
            IdleManager.StartWithTimeout(10);
            MessageBox.Show("Отсчёт бездействия запущен: 10 секунд." +
                Environment.NewLine +
                "Не трогайте мышь и клавиатуру — через 10 секунд система" +
                Environment.NewLine + "должна заблокироваться и вернуть на форму авторизации.",
                "Проверка блокировки", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        /// <summary>
        /// Загружает список сотрудников (ФИО) в выпадающий список.
        /// Логин выбирается из списка, обработка ведётся по логину.
        /// </summary>
        private void LoadUsers()
        {
            try
            {
                using (MySqlConnection conn = new MySqlConnection(connectionString))
                {
                    conn.Open();

                    using (MySqlCommand cmd = new MySqlCommand(
                        "SELECT u.idUser, u.login, u.FIO FROM User u ORDER BY u.FIO", conn))
                    {
                        using (MySqlDataAdapter adapter = new MySqlDataAdapter(cmd))
                        {
                            DataTable table = new DataTable();
                            adapter.Fill(table);

                            cmbUser.DisplayMember = "FIO";
                            cmbUser.ValueMember = "login";
                            cmbUser.DataSource = table;

                            if (cmbUser.Items.Count > 0)
                                cmbUser.SelectedIndex = -1;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // Список сотрудников не критичен: логин можно ввести вручную
                MessageBox.Show("Не удалось загрузить список сотрудников: " + ex.Message,
                    "Авторизация", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>При выборе сотрудника подставляем его логин в поле ввода.</summary>
        private void cmbUser_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cmbUser.SelectedItem == null) return;

            DataRowView row = cmbUser.SelectedItem as DataRowView;
            if (row == null) return;

            object login = row["login"];
            if (login != null)
            {
                txtLogin.Text = login.ToString();
                txtLogin.Focus();
            }
        }

        private void btnLogin_Click(object sender, EventArgs e)
        {
            string login = txtLogin.Text.Trim();
            string password = txtPassword.Text;

            // --- Учётная запись по умолчанию (не привязана к БД) ---
            if (IsDefaultAdmin(login, password))
            {
                EnterAsDefaultAdmin(login);
                return;
            }

            // --- Проверка обязательных полей ---
            if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
            {
                MessageBox.Show("Введите логин и пароль!");
                txtLogin.Focus();
                return;
            }

            // --- Проверка длины логина (4…32 символа) ---
            if (!ValidationHelper.IsLogin(login))
            {
                MessageBox.Show(login.Length < 4
                    ? "Логин должен содержать минимум 4 символа!"
                    : "Логин должен содержать максимум 32 символа!");
                txtLogin.Focus();
                txtLogin.SelectAll();
                return;
            }

            // --- Проверка длины пароля (8…64 символа) ---
            if (!ValidationHelper.IsPassword(password))
            {
                MessageBox.Show(password.Length < 8
                    ? "Пароль должен содержать минимум 8 символов!"
                    : "Пароль должен содержать максимум 64 символа!");
                txtPassword.Focus();
                txtPassword.SelectAll();
                return;
            }

            try
            {
                using (MySqlConnection conn = new MySqlConnection(connectionString))
                {
                    conn.Open();

                    // Пароль в базе хранится в виде хеша SHA-256
                    string sql = @"
                        SELECT u.idUser, u.login, u.FIO, u.password, r.Title AS RoleName
                        FROM User u
                        JOIN Role r ON u.role_id = r.idRole
                        WHERE u.login = @login";

                    using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@login", login);

                        using (MySqlDataReader reader = cmd.ExecuteReader())
                        {
                            if (!reader.Read())
                            {
                                _failedAttempts++;
                                HandleFailedLogin();
                                return;
                            }

                            string stored = reader["password"] == null ? "" : reader["password"].ToString();
                            bool correct;

                            if (PasswordHasher.IsHash(stored))
                            {
                                correct = PasswordHasher.Verify(password, stored);
                            }
                            else
                            {
                                // Старый пароль в открытом виде — сравниваем и переводим в хеш
                                correct = string.Equals(stored, password, StringComparison.Ordinal);
                            }

                            if (!correct)
                            {
                                _failedAttempts++;
                                HandleFailedLogin();
                                return;
                            }

                            int userId = Convert.ToInt32(reader["idUser"]);
                            string fio = reader["FIO"].ToString();
                            string role = reader["RoleName"].ToString();
                            string userLogin = reader["login"].ToString();

                            // УСПЕХ: сохраняем пользователя в сессию и сбрасываем счётчик
                            _failedAttempts = 0;

                            Session.UserId = userId;
                            Session.Fio = fio;
                            Session.Login = userLogin;
                            Session.Role = role;

                            // Если пароль был в открытом виде — сохраняем его в виде хеша
                            if (!PasswordHasher.IsHash(stored))
                                UpdatePasswordToHash(userId, password);

                            OpenFormByRole(Session.Role);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка БД: " + ex.Message);
            }
        }

        /// <summary>
        /// Проверяет учётную запись по умолчанию (admin/admin),
        /// которая не привязана к базе данных.
        /// </summary>
        private bool IsDefaultAdmin(string login, string password)
        {
            if (string.IsNullOrWhiteSpace(login)) return false;

            if (!string.Equals(login, AppSettings.DefaultAdminLogin, StringComparison.OrdinalIgnoreCase))
                return false;

            return string.Equals(password, AppSettings.DefaultAdminPassword, StringComparison.Ordinal);
        }

        /// <summary>Вход в систему под учётной записью по умолчанию (роль — администратор).</summary>
        private void EnterAsDefaultAdmin(string login)
        {
            _failedAttempts = 0;

            Session.UserId = FindAdministratorId();
            Session.Fio = "Администратор (учётная запись по умолчанию)";
            Session.Login = login;
            Session.Role = "Администратор";

            OpenFormByRole(Session.Role);
        }

        /// <summary>Ищет в базе пользователя с ролью администратора (для связей в таблицах).</summary>
        private int FindAdministratorId()
        {
            try
            {
                using (MySqlConnection conn = new MySqlConnection(connectionString))
                {
                    conn.Open();

                    using (MySqlCommand cmd = new MySqlCommand(
                        "SELECT u.idUser FROM User u JOIN Role r ON u.role_id = r.idRole " +
                        "WHERE r.Title = 'Администратор' LIMIT 1", conn))
                    {
                        object result = cmd.ExecuteScalar();
                        if (result != null && result != DBNull.Value)
                            return Convert.ToInt32(result);
                    }
                }
            }
            catch
            {
                // Если запрос не удался — работаем без идентификатора
            }

            return -1;
        }

        /// <summary>Переводит пароль пользователя в хеш SHA-256.</summary>
        private void UpdatePasswordToHash(int userId, string password)
        {
            try
            {
                using (MySqlConnection conn = new MySqlConnection(connectionString))
                {
                    conn.Open();

                    using (MySqlCommand cmd = new MySqlCommand(
                        "UPDATE User SET password = @p WHERE idUser = @id", conn))
                    {
                        cmd.Parameters.AddWithValue("@p", PasswordHasher.Hash(password));
                        cmd.Parameters.AddWithValue("@id", userId);
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch
            {
                // Ошибка обновления не должна мешать входу
            }
        }

        /// <summary>
        /// Обработка неверного входа: счётчик попыток и переход на форму «Капча».
        /// </summary>
        private void HandleFailedLogin()
        {
            // После 3 неудачных попыток — обязательная проверка капчей
            if (_failedAttempts >= MaxAttempts)
            {
                MessageBox.Show("Превышен лимит попыток входа (3).\nВведите код с картинки для продолжения.",
                    "Безопасность", MessageBoxButtons.OK, MessageBoxIcon.Warning);

                using (Сaptcha captchaForm = new Сaptcha())
                {
                    if (captchaForm.ShowDialog(this) == DialogResult.OK)
                    {
                        _failedAttempts = 0;
                        MessageBox.Show("Проверка пройдена. Введите логин и пароль заново.",
                            "Успех", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    else
                    {
                        MessageBox.Show("Проверка не пройдена. Приложение будет закрыто.",
                            "Блокировка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        Application.Exit();
                        return;
                    }
                }

                // После капчи поля заполняются заново
                ClearAuthFields();
                txtLogin.Focus();
            }
            else
            {
                MessageBox.Show(WrongCredentialsMessage,
                    "Ошибка авторизации", MessageBoxButtons.OK, MessageBoxIcon.Error);
                ClearAuthFields();
                txtLogin.Focus();
            }
        }

        /// <summary>
        /// Очистка полей формы авторизации.
        /// </summary>
        private void ClearAuthFields()
        {
            txtLogin.Clear();
            txtPassword.Clear();
            if (cmbUser.Items.Count > 0)
                cmbUser.SelectedIndex = -1;
        }

        /// <summary>
        /// Открытие формы, соответствующей роли пользователя.
        /// </summary>
        private void OpenFormByRole(string role)
        {
            Form nextForm = null;
            switch (role)
            {
                case "Администратор": nextForm = new Admin(); break;
                case "Товаровед": nextForm = new Merchandiser(); break;
                case "Кассир": nextForm = new Сashier(); break;
                default:
                    MessageBox.Show("Для роли '" + role + "' форма не найдена.");
                    return;
            }

            if (nextForm == null) return;

            Session.MenuForm = null; // меню ещё не открыто

            // Контроль бездействия пользователя (задание 04)
            IdleManager.Start();

            nextForm.Show();
            this.Hide();

            // Если из меню выйдут — приложение завершится.
            // При блокировке по бездействию приложение закрываться не должно.
            nextForm.FormClosed += (s, args) =>
            {
                if (!Session.IsLocked)
                    Application.Exit();
            };
        }

        // Кнопка «Выход» — закрытие приложения с подтверждением
        private void button2_Click(object sender, EventArgs e)
        {
            Ui.ExitApplication(this);
        }

        private void Authorization_Load(object sender, EventArgs e)
        {
            LoadUsers();
            txtLogin.Focus();
        }
    }
}
