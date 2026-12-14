using MySql.Data.MySqlClient;
using System;
using System.Data;
using System.Linq;
using System.Windows.Forms;

namespace Practica_zimina
{
    public partial class Customers : Form
    {
        string connectionString = DbConfig.ConnectionString;

        // Счётчик записей на форме
        private Label _lblCount;

        public Customers()
        {
            InitializeComponent();

            // Привязываем события к кнопкам (если вы не делали это через конструктор)
            this.Load += new EventHandler(Customers_Load);
            btnEdit.Click += new EventHandler(btnEdit_Click);
            btnExit.Click += new EventHandler(btnExit_Click);

            // Событие клика по строке в таблице (чтобы данные перекидывались в TextBox)
            dataGridView1.CellClick += new DataGridViewCellEventHandler(dataGridView1_CellClick);

            // Кнопка «Добавить» активна только при заполненных полях
            txtFIO.TextChanged += new EventHandler(CheckRequiredFields);
            txtPhone.TextChanged += new EventHandler(CheckRequiredFields);

            _lblCount = Ui.MakeLabel("Записей: 0", 700, 562);
            Controls.Add(_lblCount);
        }

        // 1. Загрузка формы
        private void Customers_Load(object sender, EventArgs e)
        {
            ApplyRoleRights();
            LoadData();
        }

        /// <summary>
        /// Права роли: изменение клиентов доступно кассиру, администратору и товароведу — просмотр.
        /// </summary>
        private void ApplyRoleRights()
        {
            bool canEdit = Session.CanEdit("customers");
            btnAdd.Enabled = canEdit;
            btnEdit.Enabled = canEdit;
            btnDelete.Enabled = canEdit;
            txtFIO.ReadOnly = !canEdit;
            txtPhone.ReadOnly = !canEdit;
            if (!canEdit) CheckRequiredFields(null, EventArgs.Empty);
        }

        // Метод загрузки данных из БД
        private void LoadData()
        {
            try
            {
                using (MySqlConnection connection = new MySqlConnection(connectionString))
                {
                    connection.Open();
                    // Берем ID, Имя и Телефон. Обратите внимание: в вашей БД поле называется name, а не FIO
                    string query = "SELECT idCustomer, name, phone FROM Customer";

                    MySqlDataAdapter adapter = new MySqlDataAdapter(query, connection);
                    DataTable table = new DataTable();
                    adapter.Fill(table);

                    // По ТЗ телефон в списке скрывается — показываем только последние цифры
                    if (table.Columns.Contains("phone"))
                    {
                        DataColumn masked = table.Columns.Add("phone_masked", typeof(string));
                        foreach (DataRow r in table.Rows)
                        {
                            r["phone_masked"] = MaskPhone(Convert.ToString(r["phone"]));
                        }
                    }

                    dataGridView1.DataSource = table;

                    // Скрываем колонку с ID, чтобы она не мешала визуально
                    if (dataGridView1.Columns["idCustomer"] != null)
                        dataGridView1.Columns["idCustomer"].Visible = false;

                    // Переименовываем заголовки для красоты
                    if (dataGridView1.Columns["name"] != null)
                        dataGridView1.Columns["name"].HeaderText = "ФИО";
                    if (dataGridView1.Columns["phone"] != null)
                        dataGridView1.Columns["phone"].Visible = false; // полный телефон скрыт
                    if (dataGridView1.Columns["phone_masked"] != null)
                    {
                        dataGridView1.Columns["phone_masked"].HeaderText = "Телефон";
                        dataGridView1.Columns["phone_masked"].ReadOnly = true;
                    }

                    // Сквозная нумерация записей
                    Ui.EnableRowNumbering(dataGridView1);
                }

                if (_lblCount != null)
                    _lblCount.Text = "Записей: " + dataGridView1.Rows.Count;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки: " + ex.Message);
            }
        }

        /// <summary>
        /// Маскирование телефона: видны только последние 4 цифры.
        /// </summary>
        public static string MaskPhone(string phone)
        {
            if (string.IsNullOrWhiteSpace(phone)) return "";
            string digits = new string(phone.Where(char.IsDigit).ToArray());
            if (digits.Length <= 4) return new string('*', digits.Length);
            return new string('*', digits.Length - 4) + digits.Substring(digits.Length - 4);
        }

        // 2. Клик по таблице — заполняем TextBox'ы
        private void dataGridView1_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0) // Если кликнули не по заголовку
            {
                DataGridViewRow row = dataGridView1.Rows[e.RowIndex];
                txtFIO.Text = Convert.ToString(row.Cells["name"].Value);
                txtPhone.Text = Convert.ToString(row.Cells["phone"].Value);
            }
        }

        /// <summary>
        /// Проверка заполненности и корректности данных клиента.
        /// </summary>
        private bool ValidateFields(out string error)
        {
            error = "";

            string fio = txtFIO.Text.Trim();
            string phone = txtPhone.Text.Trim();

            if (string.IsNullOrWhiteSpace(fio))
            {
                error = "Введите ФИО клиента!";
                return false;
            }
            if (!ValidationHelper.OnlyRussianAndDash(fio))
            {
                error = "ФИО должно содержать только русские буквы, пробел и дефис!";
                return false;
            }
            if (string.IsNullOrWhiteSpace(phone))
            {
                error = "Введите телефон клиента!";
                return false;
            }
            if (!ValidationHelper.OnlyDigits(phone))
            {
                error = "Телефон должен состоять только из цифр!";
                return false;
            }
            return true;
        }

        /// <summary>
        /// Кнопка «Добавить» активна, только если поля заполнены корректно.
        /// </summary>
        private void CheckRequiredFields(object sender, EventArgs e)
        {
            string error;
            bool ok = ValidateFields(out error);
            if (!Session.CanEdit("customers")) { btnAdd.Enabled = false; return; }
            btnAdd.Enabled = ok;
        }

        /// <summary>
        /// Проверка на дубликат (ФИО + телефон).
        /// </summary>
        private bool IsDuplicate(string fio, string phone, int excludeId)
        {
            try
            {
                using (MySqlConnection connection = new MySqlConnection(connectionString))
                {
                    connection.Open();
                    string query = "SELECT COUNT(*) FROM Customer WHERE name = @name AND phone = @phone AND idCustomer <> @id";
                    MySqlCommand command = new MySqlCommand(query, connection);
                    command.Parameters.AddWithValue("@name", fio);
                    command.Parameters.AddWithValue("@phone", phone);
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

            if (IsDuplicate(txtFIO.Text.Trim(), txtPhone.Text.Trim(), -1))
            {
                MessageBox.Show("Клиент с такими ФИО и телефоном уже существует!");
                return;
            }

            try
            {
                using (MySqlConnection connection = new MySqlConnection(connectionString))
                {
                    connection.Open();
                    string query = "INSERT INTO Customer (name, phone) VALUES (@name, @phone)";
                    MySqlCommand command = new MySqlCommand(query, connection);

                    command.Parameters.AddWithValue("@name", txtFIO.Text.Trim());
                    command.Parameters.AddWithValue("@phone", txtPhone.Text.Trim());

                    command.ExecuteNonQuery();

                    MessageBox.Show("Клиент успешно добавлен!");

                    // Очищаем поля и обновляем таблицу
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
            // Проверяем, выбрана ли строка в таблице
            if (dataGridView1.SelectedRows.Count == 0)
            {
                MessageBox.Show("Выберите клиента в таблице для редактирования!");
                return;
            }

            string error;
            if (!ValidateFields(out error))
            {
                MessageBox.Show(error);
                return;
            }

            // Получаем ID выбранной строки из скрытой колонки
            int id = Convert.ToInt32(dataGridView1.SelectedRows[0].Cells["idCustomer"].Value);

            if (IsDuplicate(txtFIO.Text.Trim(), txtPhone.Text.Trim(), id))
            {
                MessageBox.Show("Клиент с такими ФИО и телефоном уже существует!");
                return;
            }

            try
            {
                using (MySqlConnection connection = new MySqlConnection(connectionString))
                {
                    connection.Open();
                    string query = "UPDATE Customer SET name = @name, phone = @phone WHERE idCustomer = @id";
                    MySqlCommand command = new MySqlCommand(query, connection);

                    command.Parameters.AddWithValue("@name", txtFIO.Text.Trim());
                    command.Parameters.AddWithValue("@phone", txtPhone.Text.Trim());
                    command.Parameters.AddWithValue("@id", id);

                    command.ExecuteNonQuery();

                    MessageBox.Show("Данные клиента обновлены!");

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
                MessageBox.Show("Выберите клиента в таблице для удаления!");
                return;
            }

            // Спрашиваем подтверждение
            DialogResult result = MessageBox.Show("Вы уверены, что хотите удалить этого клиента?",
                "Удаление", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (result == DialogResult.Yes)
            {
                int id = Convert.ToInt32(dataGridView1.SelectedRows[0].Cells["idCustomer"].Value);

                try
                {
                    using (MySqlConnection connection = new MySqlConnection(connectionString))
                    {
                        connection.Open();
                        string query = "DELETE FROM Customer WHERE idCustomer = @id";
                        MySqlCommand command = new MySqlCommand(query, connection);

                        command.Parameters.AddWithValue("@id", id);

                        command.ExecuteNonQuery();

                        MessageBox.Show("Клиент удален!");

                        ClearFields();
                        LoadData();
                    }
                }
                catch (MySqlException ex)
                {
                    // Если у клиента есть продажи, БД не даст его удалить (ошибка внешнего ключа)
                    if (ex.Number == 1451)
                    {
                        MessageBox.Show("Невозможно удалить клиента, так как у него есть оформленные продажи в системе!");
                    }
                    else
                    {
                        MessageBox.Show("Ошибка удаления: " + ex.Message);
                    }
                }
            }
        }

        /// <summary>
        /// Очистка полей формы.
        /// </summary>
        private void ClearFields()
        {
            txtFIO.Clear();
            txtPhone.Clear();
            CheckRequiredFields(null, EventArgs.Empty);
        }

        // 6. Кнопка ВЫХОД — возврат в меню
        private void btnExit_Click(object sender, EventArgs e)
        {
            Ui.ReturnToMenu(this);
        }
    }
}
