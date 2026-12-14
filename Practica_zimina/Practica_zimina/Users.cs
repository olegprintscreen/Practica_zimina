using MySql.Data.MySqlClient;
using System;
using System.Data;
using System.Windows.Forms;
using System.Collections.Generic;

namespace Practica_zimina
{
    public partial class Users : Form
    {
        string connectionString = DbConfig.ConnectionString;

        // Счётчик записей на форме
        private Label _lblCount;

        // True, если пароль пользователя загружен из базы
        // (в базе хранится только хеш SHA-256).
        private bool _passwordLoaded;

        public Users()
        {
            InitializeComponent();

            // Привязка событий

            // Клик по таблице для заполнения полей
            dataGridView1.CellClick += new DataGridViewCellEventHandler(dataGridView1_CellClick);

            // Кнопка «Добавить» активна только при полностью заполненных полях
            txtLogin.TextChanged += new EventHandler(CheckRequiredFields);
            txtPassword.TextChanged += new EventHandler(CheckRequiredFields);
            txtFIO.TextChanged += new EventHandler(CheckRequiredFields);
            cmbRole.SelectedIndexChanged += new EventHandler(CheckRequiredFields);

            // Ограничения длины по ТЗ
            txtLogin.MaxLength = 32;
            txtPassword.MaxLength = 64;

            _lblCount = Ui.MakeLabel("Записей: 0", 700, 562);
            Controls.Add(_lblCount);
        }

        // 1. Загрузка формы
        private void Users_Load(object sender, EventArgs e)
        {
            ApplyRoleRights();
            LoadRoles(); // Сначала загружаем роли в ComboBox
            LoadData();  // Потом загружаем пользователей в таблицу
        }

        /// <summary>
        /// Управление пользователями доступно только администратору.
        /// </summary>
        private void ApplyRoleRights()
        {
            bool canEdit = Session.CanEdit("users");
            btnAdd.Enabled = canEdit;
            btnEdit.Enabled = canEdit;
            btnDelete.Enabled = canEdit;
            txtLogin.ReadOnly = !canEdit;
            txtPassword.ReadOnly = !canEdit;
            txtFIO.ReadOnly = !canEdit;
            cmbRole.Enabled = canEdit;
            if (!canEdit) CheckRequiredFields(null, EventArgs.Empty);
        }

        // Три роли системы по техническому заданию
        private static readonly string[] RoleTitles = { "Администратор", "Товаровед", "Кассир" };

        /// <summary>
        /// Метод загрузки ролей в ComboBox.
        /// В списке ролей всегда только три роли: Администратор, Товаровед, Кассир.
        /// </summary>
        private void LoadRoles()
        {
            try
            {
                using (MySqlConnection connection = new MySqlConnection(connectionString))
                {
                    connection.Open();

                    // Читаем idRole для каждой из трёх ролей
                    Dictionary<string, int> roleIds = new Dictionary<string, int>();
                    using (MySqlCommand cmd = new MySqlCommand(
                        "SELECT idRole, Title FROM Role", connection))
                    using (MySqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            string title = Convert.ToString(reader["Title"]).Trim();
                            int id = Convert.ToInt32(reader["idRole"]);

                            bool needed = false;
                            foreach (string t in RoleTitles)
                                if (string.Equals(t, title, StringComparison.OrdinalIgnoreCase))
                                    needed = true;

                            if (needed && !roleIds.ContainsKey(title))
                                roleIds[title] = id;
                        }
                    }

                    // Если какой-то роли нет в базе — создаём её
                    foreach (string title in RoleTitles)
                    {
                        if (roleIds.ContainsKey(title)) continue;

                        using (MySqlCommand cmd = new MySqlCommand(
                            "INSERT INTO Role (Title) VALUES (@t)", connection))
                        {
                            cmd.Parameters.AddWithValue("@t", title);
                            cmd.ExecuteNonQuery();
                        }

                        using (MySqlCommand cmd = new MySqlCommand(
                            "SELECT idRole FROM Role WHERE Title = @t", connection))
                        {
                            cmd.Parameters.AddWithValue("@t", title);
                            object result = cmd.ExecuteScalar();
                            if (result != null) roleIds[title] = Convert.ToInt32(result);
                        }
                    }

                    // Формируем ComboBox строго из трёх ролей
                    DataTable dt = new DataTable();
                    dt.Columns.Add("idRole", typeof(int));
                    dt.Columns.Add("Title", typeof(string));

                    foreach (string title in RoleTitles)
                    {
                        if (!roleIds.ContainsKey(title)) continue;
                        dt.Rows.Add(roleIds[title], title);
                    }

                    cmbRole.DataSource = dt;
                    cmbRole.DisplayMember = "Title";  // Что показывать пользователю
                    cmbRole.ValueMember = "idRole";   // Что использовать как значение (ID)
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки ролей: " + ex.Message);
            }
        }

        // Метод загрузки данных из БД в таблицу
        private void LoadData()
        {
            try
            {
                using (MySqlConnection connection = new MySqlConnection(connectionString))
                {
                    connection.Open();
                    // Связываем таблицу User и Role (JOIN), чтобы показать название роли, а не ID
                    string query = @"
                        SELECT
                            u.idUser,
                            u.login,
                            CASE WHEN CHAR_LENGTH(u.password) = 64 THEN '********' ELSE u.password END AS password,
                            u.FIO,
                            r.Title AS RoleName,
                            u.role_id
                        FROM User u
                        LEFT JOIN Role r ON u.role_id = r.idRole";

                    MySqlDataAdapter adapter = new MySqlDataAdapter(query, connection);
                    DataTable table = new DataTable();
                    adapter.Fill(table);

                    dataGridView1.DataSource = table;

                    // Настройка внешнего вида
                    dataGridView1.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
                    dataGridView1.Columns["idUser"].Visible = false; // Скрываем ID
                    dataGridView1.Columns["role_id"].Visible = false; // Скрываем ID роли
                    dataGridView1.Columns["login"].HeaderText = "Логин";
                    dataGridView1.Columns["password"].HeaderText = "Пароль";
                    dataGridView1.Columns["FIO"].HeaderText = "ФИО";
                    dataGridView1.Columns["RoleName"].HeaderText = "Роль";

                    // Сквозная нумерация записей
                    Ui.EnableRowNumbering(dataGridView1);
                }

                if (_lblCount != null)
                    _lblCount.Text = "Записей: " + dataGridView1.Rows.Count;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки данных: " + ex.Message);
            }
        }

        // 2. Клик по таблице — заполняем поля
        private void dataGridView1_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0)
            {
                DataGridViewRow row = dataGridView1.Rows[e.RowIndex];

                txtLogin.Text = Convert.ToString(row.Cells["login"].Value);

                // Пароль в базе хранится в виде хеша — показываем маску,
                // сам пароль пользователь может ввести заново.
                string stored = Convert.ToString(row.Cells["password"].Value);
                if (stored == "********")
                {
                    txtPassword.Clear();
                    _passwordLoaded = false;
                }
                else
                {
                    txtPassword.Text = stored;
                    _passwordLoaded = true;
                }

                txtFIO.Text = Convert.ToString(row.Cells["FIO"].Value);

                // Устанавливаем выбранную роль в ComboBox по её ID
                if (row.Cells["role_id"].Value != DBNull.Value)
                {
                    cmbRole.SelectedValue = row.Cells["role_id"].Value;
                }
            }
        }

        /// <summary>
        /// Проверка данных пользователя по ТЗ:
        /// логин 4–32 символа, пароль 8–64, ФИО — русские буквы и дефис, роль выбрана.
        /// </summary>
        private bool ValidateFields(out string error)
        {
            error = "";

            string login = txtLogin.Text.Trim();
            string password = txtPassword.Text;
            string fio = txtFIO.Text.Trim();

            if (string.IsNullOrWhiteSpace(login))
            {
                error = "Введите логин!";
                return false;
            }
            if (login.Length < 4 || login.Length > 32)
            {
                error = "Логин должен содержать от 4 до 32 символов!";
                return false;
            }
            if (string.IsNullOrWhiteSpace(password))
            {
                // При редактировании пароль можно не менять — останется прежний
                if (_passwordLoaded)
                {
                    error = "";
                }
                else if (dataGridView1.SelectedRows.Count > 0)
                {
                    error = "";
                }
                else
                {
                    error = "Введите пароль!";
                    return false;
                }
            }
            else if (password.Length < 8 || password.Length > 64)
            {
                error = "Пароль должен содержать от 8 до 64 символов!";
                return false;
            }
            if (string.IsNullOrWhiteSpace(fio))
            {
                error = "Введите ФИО пользователя!";
                return false;
            }
            if (!ValidationHelper.OnlyRussianAndDash(fio))
            {
                error = "ФИО должно содержать только русские буквы, пробел и дефис!";
                return false;
            }
            if (cmbRole.SelectedValue == null)
            {
                error = "Выберите роль пользователя!";
                return false;
            }
            return true;
        }

        /// <summary>
        /// Кнопка «Добавить» активна, только если данные корректны.
        /// </summary>
        private void CheckRequiredFields(object sender, EventArgs e)
        {
            string error;
            bool ok = ValidateFields(out error);
            if (!Session.CanEdit("users")) { btnAdd.Enabled = false; return; }
            btnAdd.Enabled = ok;
        }

        /// <summary>
        /// Проверка на дубликат логина.
        /// </summary>
        private bool IsDuplicateLogin(string login, int excludeId)
        {
            try
            {
                using (MySqlConnection connection = new MySqlConnection(connectionString))
                {
                    connection.Open();
                    string query = "SELECT COUNT(*) FROM User WHERE login = @login AND idUser <> @id";
                    MySqlCommand command = new MySqlCommand(query, connection);
                    command.Parameters.AddWithValue("@login", login);
                    command.Parameters.AddWithValue("@id", excludeId);
                    return Convert.ToInt32(command.ExecuteScalar()) > 0;
                }
            }
            catch
            {
                return false;
            }
        }

        // 3. Кнопка ДОБАВИТЬ
        private void btnAdd_Click(object sender, EventArgs e)
        {
            string error;
            if (!ValidateFields(out error))
            {
                MessageBox.Show(error);
                return;
            }

            if (IsDuplicateLogin(txtLogin.Text.Trim(), -1))
            {
                MessageBox.Show("Пользователь с таким логином уже существует!");
                return;
            }

            try
            {
                using (MySqlConnection connection = new MySqlConnection(connectionString))
                {
                    connection.Open();
                    string query = "INSERT INTO User (login, password, FIO, role_id) VALUES (@login, @password, @fio, @role_id)";
                    MySqlCommand command = new MySqlCommand(query, connection);

                    command.Parameters.AddWithValue("@login", txtLogin.Text.Trim());
                    // Пароль сохраняется только в виде хеша SHA-256
                    command.Parameters.AddWithValue("@password", PasswordHasher.Hash(txtPassword.Text));
                    command.Parameters.AddWithValue("@fio", txtFIO.Text.Trim());
                    command.Parameters.AddWithValue("@role_id", cmbRole.SelectedValue);

                    command.ExecuteNonQuery();
                    MessageBox.Show("Пользователь добавлен!");
                    ClearFields();
                    LoadData();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка добавления: " + ex.Message);
            }
        }

        // 4. Кнопка РЕДАКТИРОВАТЬ
        private void btnEdit_Click(object sender, EventArgs e)
        {
            if (dataGridView1.SelectedRows.Count == 0)
            {
                MessageBox.Show("Выберите пользователя в таблице!");
                return;
            }

            string error;
            if (!ValidateFields(out error))
            {
                MessageBox.Show(error);
                return;
            }

            int id = Convert.ToInt32(dataGridView1.SelectedRows[0].Cells["idUser"].Value);

            if (IsDuplicateLogin(txtLogin.Text.Trim(), id))
            {
                MessageBox.Show("Пользователь с таким логином уже существует!");
                return;
            }

            try
            {
                using (MySqlConnection connection = new MySqlConnection(connectionString))
                {
                    connection.Open();
                    string query = "UPDATE User SET login = @login, password = @password, FIO = @fio, role_id = @role_id WHERE idUser = @id";
                    MySqlCommand command = new MySqlCommand(query, connection);

                    command.Parameters.AddWithValue("@login", txtLogin.Text.Trim());
                    // Если пароль не менялся — оставляем прежний хеш
                    command.Parameters.AddWithValue("@password", GetPasswordForSave(id));
                    command.Parameters.AddWithValue("@fio", txtFIO.Text.Trim());
                    command.Parameters.AddWithValue("@role_id", cmbRole.SelectedValue);
                    command.Parameters.AddWithValue("@id", id);

                    command.ExecuteNonQuery();
                    MessageBox.Show("Данные обновлены!");
                    ClearFields();
                    LoadData();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка редактирования: " + ex.Message);
            }
        }

        // 5. Кнопка УДАЛИТЬ
        private void btnDelete_Click(object sender, EventArgs e)
        {
            if (dataGridView1.SelectedRows.Count == 0)
            {
                MessageBox.Show("Выберите пользователя для удаления!");
                return;
            }

            DialogResult result = MessageBox.Show("Удалить этого пользователя?", "Подтверждение",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (result == DialogResult.Yes)
            {
                int id = Convert.ToInt32(dataGridView1.SelectedRows[0].Cells["idUser"].Value);

                try
                {
                    using (MySqlConnection connection = new MySqlConnection(connectionString))
                    {
                        connection.Open();
                        string query = "DELETE FROM User WHERE idUser = @id";
                        MySqlCommand command = new MySqlCommand(query, connection);
                        command.Parameters.AddWithValue("@id", id);

                        command.ExecuteNonQuery();
                        MessageBox.Show("Пользователь удален!");
                        ClearFields();
                        LoadData();
                    }
                }
                catch (MySqlException ex)
                {
                    // Ошибка 1451: Нельзя удалить, если на пользователя ссылаются продажи (в таблице Sale)
                    if (ex.Number == 1451)
                    {
                        MessageBox.Show("Невозможно удалить пользователя, так как он проводил продажи!");
                    }
                    else
                    {
                        MessageBox.Show("Ошибка удаления: " + ex.Message);
                    }
                }
            }
        }

        // Вспомогательный метод для очистки полей
        private void ClearFields()
        {
            txtLogin.Clear();
            txtPassword.Clear();
            txtFIO.Clear();
            _passwordLoaded = false;
            if (cmbRole.Items.Count > 0) cmbRole.SelectedIndex = 0;
            CheckRequiredFields(null, EventArgs.Empty);
        }

        /// <summary>
        /// Возвращает пароль для сохранения: если пользователь его не менял —
        /// остаётся прежний хеш, иначе сохраняется новый хеш SHA-256.
        /// </summary>
        private string GetPasswordForSave(int userId)
        {
            if (_passwordLoaded && !string.IsNullOrWhiteSpace(txtPassword.Text))
                return PasswordHasher.Hash(txtPassword.Text);

            try
            {
                using (MySqlConnection connection = new MySqlConnection(connectionString))
                {
                    connection.Open();
                    using (MySqlCommand command = new MySqlCommand(
                        "SELECT password FROM User WHERE idUser = @id", connection))
                    {
                        command.Parameters.AddWithValue("@id", userId);
                        object result = command.ExecuteScalar();
                        if (result != null && result != DBNull.Value)
                            return result.ToString();
                    }
                }
            }
            catch
            {
                // Если не удалось получить прежний пароль — потребуем его ввести
            }

            return PasswordHasher.Hash(txtPassword.Text);
        }

        // 6. Кнопка ВЫХОД — возврат в меню
        private void btnExit_Click(object sender, EventArgs e)
        {
            Ui.ReturnToMenu(this);
        }
    }
}
