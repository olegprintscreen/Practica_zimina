using MySql.Data.MySqlClient;
using System;
using System.Data;
using System.Windows.Forms;

namespace Practica_zimina
{
    public partial class Suppliers : Form
    {
        string connectionString = DbConfig.ConnectionString;

        // Счётчик записей на форме
        private Label _lblCount;

        public Suppliers()
        {
            InitializeComponent();

            // Привязка событий
            this.Load += new EventHandler(Suppliers_Load);
            btnAdd.Click += new EventHandler(btnAdd_Click);
            btnEdit.Click += new EventHandler(btnEdit_Click);
            btnDelete.Click += new EventHandler(btnDelete_Click);

            // Клик по таблице
            dataGridView1.CellClick += new DataGridViewCellEventHandler(dataGridView1_CellClick);

            // Кнопка «Добавить» активна только когда все обязательные поля заполнены
            txtName.TextChanged += new EventHandler(CheckRequiredFields);
            txtAddress.TextChanged += new EventHandler(CheckRequiredFields);
            txtPhone.TextChanged += new EventHandler(CheckRequiredFields);

            _lblCount = Ui.MakeLabel("Записей: 0", 700, 570);
            Controls.Add(_lblCount);
        }

        // 1. Загрузка формы
        private void Suppliers_Load(object sender, EventArgs e)
        {
            ApplyRoleRights();
            LoadData();
        }

        /// <summary>
        /// Права роли: изменение поставщиков доступно только товароведу.
        /// </summary>
        private void ApplyRoleRights()
        {
            bool canEdit = Session.CanEdit("suppliers");
            btnAdd.Enabled = canEdit;
            btnEdit.Enabled = canEdit;
            btnDelete.Enabled = canEdit;
            txtName.ReadOnly = !canEdit;
            txtAddress.ReadOnly = !canEdit;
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
                    // Выбираем данные поставщиков
                    string query = "SELECT idSupplier, name, address, phone FROM Supplier";

                    MySqlDataAdapter adapter = new MySqlDataAdapter(query, connection);
                    DataTable table = new DataTable();
                    adapter.Fill(table);

                    dataGridView1.DataSource = table;

                    // Настройка внешнего вида
                    dataGridView1.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

                    if (dataGridView1.Columns["idSupplier"] != null)
                        dataGridView1.Columns["idSupplier"].Visible = false; // Скрываем ID

                    // Переименовываем заголовки
                    if (dataGridView1.Columns["name"] != null)
                        dataGridView1.Columns["name"].HeaderText = "Название организации";
                    if (dataGridView1.Columns["address"] != null)
                        dataGridView1.Columns["address"].HeaderText = "Адрес";
                    if (dataGridView1.Columns["phone"] != null)
                        dataGridView1.Columns["phone"].HeaderText = "Телефон";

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

        // 2. Клик по таблице — заполняем TextBox'ы
        private void dataGridView1_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0)
            {
                DataGridViewRow row = dataGridView1.Rows[e.RowIndex];
                txtName.Text = Convert.ToString(row.Cells["name"].Value);
                txtAddress.Text = Convert.ToString(row.Cells["address"].Value);
                txtPhone.Text = Convert.ToString(row.Cells["phone"].Value);
            }
        }

        /// <summary>
        /// Проверка заполненности обязательных полей и корректности данных.
        /// Возвращает true, если данные можно сохранять.
        /// </summary>
        private bool ValidateFields(out string error)
        {
            error = "";

            string name = txtName.Text.Trim();
            string address = txtAddress.Text.Trim();
            string phone = txtPhone.Text.Trim();

            if (string.IsNullOrWhiteSpace(name))
            {
                error = "Введите название организации!";
                return false;
            }
            if (!ValidationHelper.OnlyRussianAndDash(name))
            {
                error = "Название организации должно содержать только русские буквы и дефис!";
                return false;
            }
            if (string.IsNullOrWhiteSpace(address))
            {
                error = "Введите адрес организации!";
                return false;
            }
            if (!ValidationHelper.OnlyRussianAndDash(address))
            {
                error = "Адрес должен содержать только русские буквы и дефис!";
                return false;
            }
            if (!string.IsNullOrWhiteSpace(phone) && !ValidationHelper.OnlyDigits(phone))
            {
                error = "Телефон должен состоять только из цифр!";
                return false;
            }
            return true;
        }

        /// <summary>
        /// Кнопка «Добавить» активна, только если все поля заполнены корректно.
        /// </summary>
        private void CheckRequiredFields(object sender, EventArgs e)
        {
            string error;
            bool ok = ValidateFields(out error);
            if (!Session.CanEdit("suppliers")) { btnAdd.Enabled = false; return; }
            btnAdd.Enabled = ok;
        }

        /// <summary>
        /// Проверка на дубликат названия поставщика.
        /// </summary>
        private bool IsDuplicate(string name, int excludeId)
        {
            try
            {
                using (MySqlConnection connection = new MySqlConnection(connectionString))
                {
                    connection.Open();
                    string query = "SELECT COUNT(*) FROM Supplier WHERE name = @name AND idSupplier <> @id";
                    MySqlCommand command = new MySqlCommand(query, connection);
                    command.Parameters.AddWithValue("@name", name);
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

            if (IsDuplicate(txtName.Text.Trim(), -1))
            {
                MessageBox.Show("Поставщик с таким названием уже существует!");
                return;
            }

            try
            {
                using (MySqlConnection connection = new MySqlConnection(connectionString))
                {
                    connection.Open();
                    string query = "INSERT INTO Supplier (name, address, phone) VALUES (@name, @address, @phone)";
                    MySqlCommand command = new MySqlCommand(query, connection);

                    command.Parameters.AddWithValue("@name", txtName.Text.Trim());
                    command.Parameters.AddWithValue("@address", txtAddress.Text.Trim());

                    // Если поле телефона пустое, отправляем NULL (чтобы не было ошибки)
                    if (string.IsNullOrWhiteSpace(txtPhone.Text))
                        command.Parameters.AddWithValue("@phone", DBNull.Value);
                    else
                        command.Parameters.AddWithValue("@phone", Convert.ToInt64(txtPhone.Text.Trim()));

                    command.ExecuteNonQuery();
                    MessageBox.Show("Поставщик добавлен!");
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
                MessageBox.Show("Выберите поставщика в таблице!");
                return;
            }

            string error;
            if (!ValidateFields(out error))
            {
                MessageBox.Show(error);
                return;
            }

            int id = Convert.ToInt32(dataGridView1.SelectedRows[0].Cells["idSupplier"].Value);

            if (IsDuplicate(txtName.Text.Trim(), id))
            {
                MessageBox.Show("Поставщик с таким названием уже существует!");
                return;
            }

            try
            {
                using (MySqlConnection connection = new MySqlConnection(connectionString))
                {
                    connection.Open();
                    string query = "UPDATE Supplier SET name = @name, address = @address, phone = @phone WHERE idSupplier = @id";
                    MySqlCommand command = new MySqlCommand(query, connection);

                    command.Parameters.AddWithValue("@name", txtName.Text.Trim());
                    command.Parameters.AddWithValue("@address", txtAddress.Text.Trim());

                    if (string.IsNullOrWhiteSpace(txtPhone.Text))
                        command.Parameters.AddWithValue("@phone", DBNull.Value);
                    else
                        command.Parameters.AddWithValue("@phone", Convert.ToInt64(txtPhone.Text.Trim()));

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
                MessageBox.Show("Выберите поставщика для удаления!");
                return;
            }

            DialogResult result = MessageBox.Show("Удалить этого поставщика?", "Подтверждение",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (result == DialogResult.Yes)
            {
                int id = Convert.ToInt32(dataGridView1.SelectedRows[0].Cells["idSupplier"].Value);

                try
                {
                    using (MySqlConnection connection = new MySqlConnection(connectionString))
                    {
                        connection.Open();
                        string query = "DELETE FROM Supplier WHERE idSupplier = @id";
                        MySqlCommand command = new MySqlCommand(query, connection);
                        command.Parameters.AddWithValue("@id", id);

                        command.ExecuteNonQuery();
                        MessageBox.Show("Поставщик удален!");
                        ClearFields();
                        LoadData();
                    }
                }
                catch (MySqlException ex)
                {
                    // Ошибка 1451: Нельзя удалить, если на поставщика ссылаются телефоны (в таблице Phone)
                    if (ex.Number == 1451)
                    {
                        MessageBox.Show("Невозможно удалить поставщика, так как у него есть товары в базе!");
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
            txtName.Clear();
            txtAddress.Clear();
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
