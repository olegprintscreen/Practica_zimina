using MySql.Data.MySqlClient;
using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using Excel = Microsoft.Office.Interop.Excel;
using Word = Microsoft.Office.Interop.Word;

namespace Practica_zimina
{
    public partial class Sales : Form
    {
        string connectionString = DbConfig.ConnectionString;

        // Пагинация: сколько записей показывать на одной странице
        private const int PageSize = 15;

        // Текущая страница (нумерация с нуля) и общее количество записей
        private int _currentPage = 0;
        private int _totalRows = 0;

        // Переменная для хранения цены выбранного телефона
        private decimal currentPhonePrice = 0;
        private int currentEditSaleId = -1;

        // Счётчик записей на форме
        private Label _lblCount;

        // Поле количества товара (корзина: количество товара в продаже).
        // Используется поле из дизайнера (numericUpDown1 + подпись label8 «Количество»).
        private NumericUpDown _numQty;

        public Sales()
        {
            InitializeComponent();
            if (DesignMode || System.ComponentModel.LicenseManager.UsageMode == System.ComponentModel.LicenseUsageMode.Designtime)
                return;
            // Привязка событий

            // События для ComboBox и CheckedListBox
            cmbPhone.SelectedIndexChanged += new EventHandler(cmbPhone_SelectedIndexChanged);
            checkedListBox1.ItemCheck += new ItemCheckEventHandler(checkedListBox1_ItemCheck);

            // Счётчик записей
            _lblCount = Ui.MakeLabel("Записей: 0", 700, 578);
            Controls.Add(_lblCount);

            // Количество товара в продаже — поле из дизайнера (numericUpDown1)
            _numQty = numericUpDown1;
            _numQty.Minimum = 1;
            _numQty.Maximum = 1000;
            _numQty.Value = 1;
            _numQty.ValueChanged += new EventHandler(numQty_ValueChanged);

            // Пагинация: кнопки «вперед» и «назад»
            // Привязка событий
            dataGridView1.CellClick += new DataGridViewCellEventHandler(dataGridView1_CellClick);
            dataGridView1.CellEndEdit += new DataGridViewCellEventHandler(dataGridView1_CellEndEdit);

            btnNext.Click += new EventHandler(btnNext_Click);
            btnPrev.Click += new EventHandler(btnPrev_Click);

            // Кнопка смены статуса продажи — только для администратора
            if (Session.CanChangeSaleStatus)
            {
                Button btnStatus = Ui.MakeButton("Изменить статус", 860, 565, 180);
                btnStatus.Click += new EventHandler(btnStatus_Click);
                Controls.Add(btnStatus);
            }

            // Корзина: кнопка «Корзина» открывает форму корзины

        }

        // ---------------- КОРЗИНА ----------------

        /// <summary>
        /// Кнопка «Добавить в корзину»: выбранный телефон и покупатель
        /// добавляются в общую корзину, которую видно на форме «Корзина».
        /// </summary>
        private void btnAdd_Click(object sender, EventArgs e)
        {
            if (cmbPhone.SelectedIndex == -1)
            {
                MessageBox.Show("Выберите телефон!");
                return;
            }
            if (cmbCustomer.SelectedIndex == -1)
            {
                MessageBox.Show("Выберите покупателя!");
                return;
            }

            DataRowView row = cmbPhone.SelectedItem as DataRowView;
            if (row == null) return;

            int phoneId = Convert.ToInt32(row["idPhone"]);
            string phoneName = Convert.ToString(row["PhoneName"]);
            decimal price = Convert.ToDecimal(row["price"]);

            int customerId = Convert.ToInt32(cmbCustomer.SelectedValue);
            string customerName = Convert.ToString(cmbCustomer.Text);

            // Все товары корзины оформляются для одного клиента
            foreach (BasketItem item in BasketStore.Items)
            {
                if (item.CustomerId != customerId)
                {
                    MessageBox.Show("В корзине уже есть товары для другого клиента.\n" +
                        "Оформите заказ или удалите лишний товар из корзины.");
                    return;
                }
            }

            int qty = _numQty != null ? (int)_numQty.Value : 1;

            // Цена за штуку с учётом скидок: итоговая сумма делим на количество
            decimal unitPrice = price;
            decimal total;
            if (decimal.TryParse(txtTotalPrice.Text.Replace(",", "."),
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out total)
                && total > 0 && qty > 0)
            {
                unitPrice = Math.Round(total / qty, 2);
            }

            // Если этот же товар уже в корзине — увеличиваем количество
            BasketItem existing = null;
            foreach (BasketItem item in BasketStore.Items)
            {
                if (item.PhoneId == phoneId && item.CustomerId == customerId)
                {
                    existing = item;
                    break;
                }
            }

            if (existing != null)
            {
                existing.Qty += qty;
                existing.Price = unitPrice;
            }
            else
            {
                BasketStore.Items.Add(new BasketItem
                {
                    PhoneId = phoneId,
                    PhoneName = phoneName,
                    Price = unitPrice,
                    Qty = qty,
                    CustomerId = customerId,
                    CustomerName = customerName
                });
            }

            MessageBox.Show("Товар добавлен в корзину.");
        }

        /// <summary>
        /// Кнопка «Корзина»: открывает форму корзины, где товары можно
        /// удалить, оформить в заказ или распечатать чек.
        /// </summary>
        private void btnBasket_Click(object sender, EventArgs e)
        {
            using (Basket basket = new Basket())
            {
                // После возврата обновляем список продаж (заказ мог быть оформлен)
                basket.FormClosed += delegate(object s2, FormClosedEventArgs e2 )
                {
                    LoadData();
                };
                basket.ShowDialog(this);
            }

        }

        /// <summary>
        /// Пересчёт итога с учётом количества товара.
        /// </summary>
        private void numQty_ValueChanged(object sender, EventArgs e)
        {
            CalculateTotal();
        }

        // 1. Загрузка формы
        private void Sales_Load(object sender, EventArgs e)
        {
            // Заполняем список скидок (CheckedListBox)
            checkedListBox1.Items.Clear();
            checkedListBox1.Items.Add("Пенсионный – 5%");
            checkedListBox1.Items.Add("Студенческий – 5%");
            checkedListBox1.Items.Add("Ветеран ВОВ – 10%");
            checkedListBox1.Items.Add("Многодетные – 10%");
            checkedListBox1.Items.Add("Карта лояльности – 3%");

            ApplyRoleRights();
            LoadComboBoxes();
            LoadData();
        }

        /// <summary>
        /// Права роли: продажи оформляет кассир, администратор может исправить
        /// статус уже проведённой продажи, товаровед — только просмотр и отчёты.
        /// </summary>
        private void ApplyRoleRights()
        {
            bool canEdit = Session.CanEdit("sales");
            btnAdd.Enabled = canEdit;
            btnEdit.Enabled = canEdit;
            btnDelete.Enabled = canEdit;
            cmbPhone.Enabled = canEdit;
            cmbCustomer.Enabled = canEdit;
            checkedListBox1.Enabled = canEdit;
            txtPrice.ReadOnly = !canEdit;
            btnBasket.Enabled = canEdit;
        }

        // Метод загрузки данных в выпадающие списки
        private void LoadComboBoxes()
        {
            try
            {
                using (MySqlConnection connection = new MySqlConnection(connectionString))
                {
                    connection.Open();

                    // Загрузка телефонов (Бренд + Модель + Цена)
                    string queryPhone = @"
                        SELECT p.idPhone, CONCAT(b.name, ' ', m.name) AS PhoneName, p.price
                        FROM Phone p
                        JOIN Model m ON p.model_id = m.idModel
                        JOIN Brand b ON m.brand_id = b.idBrand";

                    MySqlDataAdapter daPhone = new MySqlDataAdapter(queryPhone, connection);
                    DataTable dtPhone = new DataTable();
                    daPhone.Fill(dtPhone);
                    cmbPhone.DataSource = dtPhone;
                    cmbPhone.DisplayMember = "PhoneName";
                    cmbPhone.ValueMember = "idPhone";

                    // Загрузка клиентов
                    string queryCustomer = "SELECT idCustomer, name FROM Customer";
                    MySqlDataAdapter daCust = new MySqlDataAdapter(queryCustomer, connection);
                    DataTable dtCust = new DataTable();
                    daCust.Fill(dtCust);
                    cmbCustomer.DataSource = dtCust;
                    cmbCustomer.DisplayMember = "name";
                    cmbCustomer.ValueMember = "idCustomer";

                    // Сбрасываем выбор, чтобы ничего не было выбрано по умолчанию
                    cmbPhone.SelectedIndex = -1;
                    cmbCustomer.SelectedIndex = -1;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки списков: " + ex.Message);
            }
        }

        // Метод загрузки данных из БД в DataGridView (постранично, по 15 записей)
        private void LoadData()
        {
            try
            {
                using (MySqlConnection connection = new MySqlConnection(connectionString))
                {
                    connection.Open();

                    // Базовый запрос без колонки status — он есть не в каждой схеме
                    string from = @"
                        FROM Sale s
                        JOIN Phone p ON s.phone_id = p.idPhone
                        JOIN Model m ON p.model_id = m.idModel
                        JOIN Brand b ON m.brand_id = b.idBrand
                        JOIN Customer c ON s.customer_id = c.idCustomer
                        JOIN User u ON s.user_id = u.idUser";

                    string select = @"
                        SELECT
                            s.idSale,
                            s.phone_id,
                            s.customer_id,
                            CONCAT(b.name, ' ', m.name) AS 'Телефон',
                            c.name AS 'Покупатель',
                            s.quantity AS 'Кол-во',
                            s.total_price AS 'Сумма',
                            u.login AS 'Продавец'";

                    // Если в таблице Sale есть колонка status — показываем её
                    MySqlCommand chk = new MySqlCommand(
                        "SELECT COUNT(*) FROM information_schema.COLUMNS " +
                        "WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'Sale' AND COLUMN_NAME = 'status'",
                        connection);
                    bool hasStatus = Convert.ToInt32(chk.ExecuteScalar()) > 0;
                    if (hasStatus)
                        select = select.Replace("u.login AS 'Продавец'", "u.login AS 'Продавец', s.status AS 'Статус'");

                    // Всего записей — чтобы посчитать количество страниц
                    MySqlCommand countCmd = new MySqlCommand("SELECT COUNT(*) " + from, connection);
                    _totalRows = Convert.ToInt32(countCmd.ExecuteScalar());

                    int pages = PageCount;
                    if (_currentPage >= pages) _currentPage = pages - 1;
                    if (_currentPage < 0) _currentPage = 0;

                    // Выдаём только нужную страницу
                    string query = select + from + " ORDER BY s.idSale DESC LIMIT @limit OFFSET @offset";

                    MySqlCommand cmd = new MySqlCommand(query, connection);
                    cmd.Parameters.AddWithValue("@limit", PageSize);
                    cmd.Parameters.AddWithValue("@offset", _currentPage * PageSize);

                    MySqlDataAdapter adapter = new MySqlDataAdapter(cmd);
                    DataTable table = new DataTable();
                    adapter.Fill(table);

                    dataGridView1.DataSource = table;

                    // Настройки отображения
                    if (dataGridView1.Columns["idSale"] != null)
                        dataGridView1.Columns["idSale"].Visible = false; // Скрываем ID продажи
                    if (dataGridView1.Columns["phone_id"] != null)
                        dataGridView1.Columns["phone_id"].Visible = false;
                    if (dataGridView1.Columns["customer_id"] != null)
                        dataGridView1.Columns["customer_id"].Visible = false;

                    dataGridView1.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

                    // Статус продажи (если в БД есть колонка status)
                    if (dataGridView1.Columns["Статус"] != null)
                        dataGridView1.Columns["Статус"].HeaderText = "Статус";

                    // Сквозная нумерация записей по всему списку
                    int offset = _currentPage * PageSize;
                    Ui.EnableRowNumbering(dataGridView1, delegate(int rowIndex)
                    {
                        return offset + rowIndex + 1;
                    });
                }

                UpdatePagination();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки продаж: " + ex.Message);
            }
        }

        // Количество страниц (минимум одна, даже если записей нет)
        private int PageCount
        {
            get
            {
                int count = (int)Math.Ceiling(_totalRows / (double)PageSize);
                return count < 1 ? 1 : count;
            }
        }

        // Обновляет подпись со счётчиком записей и состояние кнопок пагинации
        private void UpdatePagination()
        {
            if (_lblCount != null)
            {
                int from = _totalRows == 0 ? 0 : _currentPage * PageSize + 1;
                int to = Math.Min((_currentPage + 1) * PageSize, _totalRows);
                _lblCount.Text = string.Format("Записей: {0} (стр. {1} из {2}, показано {3}-{4})",
                    _totalRows, _currentPage + 1, PageCount, from, to);
            }

            if (btnPrev != null) btnPrev.Enabled = _currentPage > 0;
            if (btnNext != null) btnNext.Enabled = _currentPage < PageCount - 1;
        }

        // Кнопка «назад» — предыдущая страница
        private void btnPrev_Click(object sender, EventArgs e)
        {
            if (_currentPage <= 0) return;
            _currentPage--;
            LoadData();
        }

        // Кнопка «вперед» — следующая страница
        private void btnNext_Click(object sender, EventArgs e)
        {
            if (_currentPage >= PageCount - 1) return;
            _currentPage++;
            LoadData();
        }

        // 2. Выбор телефона в ComboBox (Автоматическая подстановка цены)
        private void cmbPhone_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cmbPhone.SelectedIndex >= 0)
            {
                DataRowView row = cmbPhone.SelectedItem as DataRowView;
                if (row != null)
                {
                    currentPhonePrice = Convert.ToDecimal(row["price"]);
                    txtPrice.Text = currentPhonePrice.ToString();
                    CalculateTotal(); // Пересчитываем итог
                }
            }
        }

        // 3. Событие изменения галочек в CheckedListBox
        private void checkedListBox1_ItemCheck(object sender, ItemCheckEventArgs e)
        {
            // Событие срабатывает ДО того, как галочка визуально изменится.
            // Поэтому используем BeginInvoke, чтобы пересчитать цену ПОСЛЕ изменения.
            this.BeginInvoke((MethodInvoker)delegate
            {
                CalculateTotal();
            });
        }

        // 4. Расчет итоговой цены со скидками
        private void CalculateTotal()
        {
            if (currentPhonePrice == 0) return;

            decimal discountPercent = 0;

            // Считаем сумму процентов всех отмеченных галочек
            foreach (var item in checkedListBox1.CheckedItems)
            {
                string text = item.ToString();
                if (text.Contains("Пенсионный")) discountPercent += 5;
                else if (text.Contains("Студенческий")) discountPercent += 5;
                else if (text.Contains("Ветеран ВОВ")) discountPercent += 10;
                else if (text.Contains("Многодетные")) discountPercent += 10;
                else if (text.Contains("Карта лояльности")) discountPercent += 3;
            }

            // Вычисляем скидку и итоговую сумму
            decimal discountAmount = currentPhonePrice * (discountPercent / 100m);
            decimal priceWithDiscount = currentPhonePrice - discountAmount;

            int qty = 1;
            if (_numQty != null) qty = (int)_numQty.Value;

            decimal total = priceWithDiscount * qty;

            txtTotalPrice.Text = total.ToString("F2"); // Округляем до 2 знаков после запятой
        }

        // Клик по строке таблицы — заполняем поля выбранной продажи
        private void dataGridView1_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;

            DataGridViewRow row = dataGridView1.Rows[e.RowIndex];

            currentEditSaleId = -1;
            if (row.Cells["idSale"].Value != null && row.Cells["idSale"].Value != DBNull.Value)
                currentEditSaleId = Convert.ToInt32(row.Cells["idSale"].Value);

            // Телефон
            if (row.Cells["phone_id"].Value != null && row.Cells["phone_id"].Value != DBNull.Value)
            {
                int phoneId = Convert.ToInt32(row.Cells["phone_id"].Value);
                for (int i = 0; i < cmbPhone.Items.Count; i++)
                {
                    DataRowView drv = cmbPhone.Items[i] as DataRowView;
                    if (drv != null && Convert.ToInt32(drv["idPhone"]) == phoneId)
                    {
                        cmbPhone.SelectedIndex = i;
                        break;
                    }
                }
            }

            // Покупатель
            if (row.Cells["customer_id"].Value != null && row.Cells["customer_id"].Value != DBNull.Value)
            {
                int customerId = Convert.ToInt32(row.Cells["customer_id"].Value);
                for (int i = 0; i < cmbCustomer.Items.Count; i++)
                {
                    DataRowView drv = cmbCustomer.Items[i] as DataRowView;
                    if (drv != null && Convert.ToInt32(drv["idCustomer"]) == customerId)
                    {
                        cmbCustomer.SelectedIndex = i;
                        break;
                    }
                }
            }

            // Количество
            if (row.Cells["Кол-во"].Value != null && row.Cells["Кол-во"].Value != DBNull.Value)
                _numQty.Value = Convert.ToDecimal(row.Cells["Кол-во"].Value);

            // Итоговая цена
            if (row.Cells["Сумма"].Value != null && row.Cells["Сумма"].Value != DBNull.Value)
                txtTotalPrice.Text = Convert.ToDecimal(row.Cells["Сумма"].Value).ToString("F2");

            currentPhonePrice = 0;
            if (cmbPhone.SelectedIndex >= 0)
            {
                DataRowView drv = cmbPhone.SelectedItem as DataRowView;
                if (drv != null) currentPhonePrice = Convert.ToDecimal(drv["price"]);
            }
        }

        // Редактирование количества или суммы прямо в таблице
        private void dataGridView1_CellEndEdit(object sender, DataGridViewCellEventArgs e)
        {
            if (currentEditSaleId == -1) return;
            if (e.RowIndex < 0) return;

            string columnName = dataGridView1.Columns[e.ColumnIndex].Name;
            if (columnName != "Кол-во" && columnName != "Сумма")
            {
                // Остальные колонки правим только через форму
                LoadData();
                return;
            }

            DataGridViewRow row = dataGridView1.Rows[e.RowIndex];
            string text = Convert.ToString(row.Cells[columnName].Value).Trim();

            int quantity = 1;
            decimal total = 0;

            if (!int.TryParse(text, out quantity) || quantity < 1 || quantity > 1000)
            {
                MessageBox.Show("Количество должно быть целым числом от 1 до 1000!");
                LoadData();
                return;
            }

            if (!decimal.TryParse(text, out total) || total < 0)
            {
                MessageBox.Show("Сумма должна быть положительным числом!");
                LoadData();
                return;
            }

            try
            {
                using (MySqlConnection connection = new MySqlConnection(connectionString))
                {
                    connection.Open();
                    string query = "UPDATE Sale SET quantity = @q, total_price = @tp WHERE idSale = @id";
                    MySqlCommand cmd = new MySqlCommand(query, connection);
                    cmd.Parameters.AddWithValue("@q", quantity);
                    cmd.Parameters.AddWithValue("@tp", total);
                    cmd.Parameters.AddWithValue("@id", currentEditSaleId);
                    cmd.ExecuteNonQuery();
                }
                LoadData();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка сохранения: " + ex.Message);
                LoadData();
            }
        }

        private void btnEdit_Click(object sender, EventArgs e)
        {
            if (currentEditSaleId == -1)
            {
                MessageBox.Show("Сначала выберите продажу в таблице (кликните по строке)!");
                return;
            }

            if (cmbPhone.SelectedIndex == -1 || cmbCustomer.SelectedIndex == -1)
            {
                MessageBox.Show("Выберите телефон и покупателя!");
                return;
            }

            int phoneId = Convert.ToInt32(cmbPhone.SelectedValue);
            int customerId = Convert.ToInt32(cmbCustomer.SelectedValue);
            int totalPrice = Convert.ToInt32(Math.Round(Convert.ToDecimal(txtTotalPrice.Text)));

            try
            {
                using (MySqlConnection connection = new MySqlConnection(connectionString))
                {
                    connection.Open();
                    // Обновляем запись в БД
                    string query = @"UPDATE Sale
                                     SET phone_id = @p, customer_id = @c, quantity = @q, total_price = @tp
                                     WHERE idSale = @id";
                    MySqlCommand cmd = new MySqlCommand(query, connection);
                    cmd.Parameters.AddWithValue("@p", phoneId);
                    cmd.Parameters.AddWithValue("@c", customerId);
                    cmd.Parameters.AddWithValue("@q", _numQty != null ? (int)_numQty.Value : 1);
                    cmd.Parameters.AddWithValue("@tp", totalPrice);
                    cmd.Parameters.AddWithValue("@id", currentEditSaleId);

                    cmd.ExecuteNonQuery();

                    MessageBox.Show("Продажа успешно обновлена!");

                    ClearFields();
                    LoadData();
                    currentEditSaleId = -1; // Сбрасываем ID
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка обновления: " + ex.Message);
            }
        }

        // 6. Кнопка УДАЛИТЬ (Удаление записи о продаже)
        private void btnDelete_Click(object sender, EventArgs e)
        {
            if (dataGridView1.SelectedRows.Count == 0)
            {
                MessageBox.Show("Выберите запись в таблице для удаления!");
                return;
            }

            DialogResult result = MessageBox.Show("Вы уверены, что хотите удалить эту продажу?", "Подтверждение",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (result == DialogResult.Yes)
            {
                int id = Convert.ToInt32(dataGridView1.SelectedRows[0].Cells["idSale"].Value);

                try
                {
                    using (MySqlConnection connection = new MySqlConnection(connectionString))
                    {
                        connection.Open();
                        MySqlCommand cmd = new MySqlCommand("DELETE FROM Sale WHERE idSale = @id", connection);
                        cmd.Parameters.AddWithValue("@id", id);
                        cmd.ExecuteNonQuery();

                        MessageBox.Show("Продажа удалена!");
                        ClearFields();
                        LoadData();
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка удаления: " + ex.Message);
                }
            }
        }

        // 7. Кнопка ОТЧЕТ В EXCEL
        private void btnReport_Click(object sender, EventArgs e)
        {
            DateTime startDate = dtpStart.Value.Date;
            DateTime endDate = dtpEnd.Value.Date.AddDays(1).AddSeconds(-1);

            try
            {
                // 2. Делаем запрос к БД, фильтруя по дате и группируя для подсчета итогов
                using (MySqlConnection connection = new MySqlConnection(connectionString))
                {
                    connection.Open();
                    string query = @"
                SELECT
                    CONCAT(b.name, ' ', m.name) AS 'Телефон',
                    c.name AS 'Покупатель',
                    s.total_price AS 'Сумма',
                    s.sale_date AS 'Дата'
                FROM Sale s
                JOIN Phone p ON s.phone_id = p.idPhone
                JOIN Model m ON p.model_id = m.idModel
                JOIN Brand b ON m.brand_id = b.idBrand
                JOIN Customer c ON s.customer_id = c.idCustomer
                WHERE s.sale_date >= @start AND s.sale_date <= @end";

                    MySqlCommand cmd = new MySqlCommand(query, connection);
                    cmd.Parameters.AddWithValue("@start", startDate);
                    cmd.Parameters.AddWithValue("@end", endDate);

                    MySqlDataAdapter adapter = new MySqlDataAdapter(cmd);
                    DataTable reportTable = new DataTable();
                    adapter.Fill(reportTable);

                    if (reportTable.Rows.Count == 0)
                    {
                        MessageBox.Show("За выбранный период продаж нет.");
                        return;
                    }

                    // 3. Считаем общую сумму
                    decimal totalSum = 0;
                    foreach (DataRow row in reportTable.Rows)
                    {
                        totalSum += Convert.ToDecimal(row["Сумма"]);
                    }

                    // 4. Выгрузка в Excel
                    Excel.Application excelApp = new Excel.Application();
                    excelApp.Visible = true;
                    Excel.Workbook workbook = excelApp.Workbooks.Add();
                    Excel.Worksheet sheet = (Excel.Worksheet)workbook.Sheets[1];

                    // Заголовки
                    sheet.Cells[1, 1] = "Отчет о выручке за период";
                    ((Excel.Range)sheet.Cells[1, 1]).Font.Bold = true;
                    ((Excel.Range)sheet.Cells[1, 1]).Font.Size = 14;
                    sheet.Cells[2, 1] = $"Период: с {startDate:dd.MM.yyyy} по {dtpEnd.Value:dd.MM.yyyy}";

                    // Шапка таблицы
                    sheet.Cells[4, 1] = "Телефон";
                    sheet.Cells[4, 2] = "Покупатель";
                    sheet.Cells[4, 3] = "Сумма (руб.)";
                    sheet.Cells[4, 4] = "Дата";

                    Excel.Range headerRange = sheet.Range["A4:D4"];
                    headerRange.Font.Bold = true;
                    headerRange.Interior.Color = Excel.XlRgbColor.rgbLightGray;

                    // Перенос данных из таблицы
                    for (int i = 0; i < reportTable.Rows.Count; i++)
                    {
                        sheet.Cells[i + 5, 1] = reportTable.Rows[i]["Телефон"].ToString();
                        sheet.Cells[i + 5, 2] = reportTable.Rows[i]["Покупатель"].ToString();
                        sheet.Cells[i + 5, 3] = reportTable.Rows[i]["Сумма"].ToString();
                        sheet.Cells[i + 5, 4] = Convert.ToDateTime(reportTable.Rows[i]["Дата"]).ToString("dd.MM.yyyy HH:mm");
                    }

                    // 5. Выводим ИТОГОВУЮ СУММУ в самом низу
                    int lastRow = reportTable.Rows.Count + 5; // следующая свободная строка
                    sheet.Cells[lastRow, 2] = "ИТОГО:";
                    ((Excel.Range)sheet.Cells[lastRow, 2]).Font.Bold = true;
                    sheet.Cells[lastRow, 3] = totalSum.ToString();
                    ((Excel.Range)sheet.Cells[lastRow, 3]).Font.Bold = true;
                    ((Excel.Range)sheet.Cells[lastRow, 3]).Font.Color = Excel.XlRgbColor.rgbRed;

                    // Автоподбор ширины колонок
                    sheet.Columns.AutoFit();
                    MessageBox.Show($"Отчет сформирован! Общая выручка: {totalSum} руб.");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка при работе с Excel. Убедитесь, что MS Office установлен.\n" + ex.Message);
            }
        }

        // Вспомогательный метод для очистки полей
        private void ClearFields()
        {
            cmbPhone.SelectedIndex = -1;
            cmbCustomer.SelectedIndex = -1;
            txtPrice.Clear();
            txtTotalPrice.Clear();
            currentPhonePrice = 0;
            if (_numQty != null) _numQty.Value = 1;

            // Снимаем все галочки
            for (int i = 0; i < checkedListBox1.Items.Count; i++)
            {
                checkedListBox1.SetItemChecked(i, false);
            }
        }

        // 9. Кнопка ВЫХОД
        private void btnExit_Click(object sender, EventArgs e)
        {
            Ui.ReturnToMenu(this);
        }

        /// <summary>
        /// Смена статуса продажи (только для администратора).
        /// </summary>
        private void btnStatus_Click(object sender, EventArgs e)
        {
            if (dataGridView1.SelectedRows.Count == 0)
            {
                MessageBox.Show("Выберите продажу в таблице!");
                return;
            }

            int id = Convert.ToInt32(dataGridView1.SelectedRows[0].Cells["idSale"].Value);

            try
            {
                using (MySqlConnection connection = new MySqlConnection(connectionString))
                {
                    connection.Open();

                    // Если в таблице Sale нет колонки status — сообщаем об этом
                    MySqlCommand check = new MySqlCommand(
                        "SELECT COUNT(*) FROM information_schema.COLUMNS " +
                        "WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'Sale' AND COLUMN_NAME = 'status'",
                        connection);
                    if (Convert.ToInt32(check.ExecuteScalar()) == 0)
                    {
                        MessageBox.Show("В таблице Sale нет колонки status. " +
                            "Добавьте её командой: ALTER TABLE Sale ADD COLUMN status VARCHAR(50) DEFAULT 'Выполнена';");
                        return;
                    }

                    string[] statuses = { "Выполнена", "Возврат", "Ожидает оплаты", "Отменена" };

                    // Текущий статус
                    MySqlCommand cur = new MySqlCommand("SELECT status FROM Sale WHERE idSale = @id", connection);
                    cur.Parameters.AddWithValue("@id", id);
                    object curVal = cur.ExecuteScalar();
                    string current = curVal == null || curVal == DBNull.Value ? "" : Convert.ToString(curVal);

                    using (Form pick = new Form())
                    {
                        pick.Text = "Статус продажи";
                        pick.Size = new Size(340, 220);
                        pick.StartPosition = FormStartPosition.CenterParent;
                        pick.FormBorderStyle = FormBorderStyle.FixedDialog;

                        ComboBox box = new ComboBox();
                        box.DropDownStyle = ComboBoxStyle.DropDownList;
                        box.Location = new Point(20, 25);
                        box.Size = new Size(290, 24);
                        box.Items.AddRange(statuses);
                        box.SelectedItem = string.IsNullOrEmpty(current) ? statuses[0] : current;
                        pick.Controls.Add(box);

                        Button ok = new Button();
                        ok.Text = "Сохранить";
                        ok.Size = new Size(100, 30);
                        ok.Location = new Point(60, 70);
                        ok.Click += (s2, e2) => { pick.Tag = box.SelectedItem; pick.DialogResult = DialogResult.OK; pick.Close(); };
                        pick.Controls.Add(ok);

                        Button cancel = new Button();
                        cancel.Text = "Отмена";
                        cancel.Size = new Size(100, 30);
                        cancel.Location = new Point(180, 70);
                        cancel.DialogResult = DialogResult.Cancel;
                        pick.Controls.Add(cancel);

                        pick.AcceptButton = ok;
                        pick.CancelButton = cancel;

                        if (pick.ShowDialog(this) == DialogResult.OK && pick.Tag != null)
                        {
                            MySqlCommand upd = new MySqlCommand("UPDATE Sale SET status = @st WHERE idSale = @id", connection);
                            upd.Parameters.AddWithValue("@st", pick.Tag.ToString());
                            upd.Parameters.AddWithValue("@id", id);
                            upd.ExecuteNonQuery();

                            MessageBox.Show("Статус продажи обновлен!");
                            LoadData();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка смены статуса: " + ex.Message);
            }
        }
    }
}
