using System;
using System.Collections.Generic;
using System.Data;
using System.Windows.Forms;
using MySql.Data.MySqlClient;
using Word = Microsoft.Office.Interop.Word;

namespace Practica_zimina
{
    public partial class Basket : Form
    {
        private string connectionString = DbConfig.ConnectionString;

        // Товары, показанные в таблице (копия корзины на момент открытия формы)
        private List<BasketItem> _shown = new List<BasketItem>();

        public Basket()
        {
            InitializeComponent();

            btnDelete.Click += new EventHandler(btnDelete_Click);
            btnCheckout.Click += new EventHandler(btnCheckout_Click);
            btnReceipt.Click += new EventHandler(btnReceipt_Click);

            // Права роли: оформлять заказы может кассир, администратор и товаровед
            bool canEdit = Session.CanEdit("sales");
            btnDelete.Enabled = canEdit;
            btnCheckout.Enabled = canEdit;
            btnReceipt.Enabled = canEdit;

            LoadCart();
        }

        // ---------------- ОТРИСОВКА КОРЗИНЫ ----------------

        /// <summary>Переносит товары корзины в таблицу формы.</summary>
        private void LoadCart()
        {
            _shown = new List<BasketItem>(BasketStore.Items);

            DataTable table = new DataTable();
            table.Columns.Add("Телефон", typeof(string));
            table.Columns.Add("Покупатель", typeof(string));
            table.Columns.Add("Кол-во", typeof(int));
            table.Columns.Add("Цена", typeof(decimal));
            table.Columns.Add("Сумма", typeof(decimal));

            foreach (BasketItem item in _shown)
            {
                table.Rows.Add(item.PhoneName, item.CustomerName, item.Qty,
                    Math.Round(item.Price, 2), Math.Round(item.Sum, 2));
            }

            dataGridView1.DataSource = table;
            dataGridView1.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dataGridView1.SelectionMode = DataGridViewSelectionMode.FullRowSelect;

            Ui.EnableRowNumbering(dataGridView1);
        }

        // ---------------- УДАЛИТЬ ТОВАР ИЗ КОРЗИНЫ ----------------

        private void btnDelete_Click(object sender, EventArgs e)
        {
            if (dataGridView1.CurrentRow == null || _shown.Count == 0)
            {
                MessageBox.Show("Выберите товар в корзине!");
                return;
            }

            int index = dataGridView1.CurrentRow.Index;
            if (index < 0 || index >= _shown.Count)
            {
                MessageBox.Show("Выберите товар в корзине!");
                return;
            }

            BasketItem item = _shown[index];
            DialogResult result = MessageBox.Show(
                "Удалить товар «" + item.PhoneName + "» из корзины?", "Подтверждение",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (result != DialogResult.Yes) return;

            BasketStore.Items.Remove(item);
            LoadCart();
        }

        // ---------------- ОФОРМИТЬ ЗАКАЗ ----------------

        /// <summary>
        /// Оформление заказа: все товары корзины попадают в один заказ
        /// одного клиента (orders + order_item), а также в таблицу Sale.
        /// </summary>
        private void btnCheckout_Click(object sender, EventArgs e)
        {
            if (BasketStore.Items.Count == 0)
            {
                MessageBox.Show("Корзина пуста!");
                return;
            }

            int customerId = BasketStore.Items[0].CustomerId;
            string customerName = BasketStore.Items[0].CustomerName;
            int userId = Session.UserId > 0 ? Session.UserId : 1;

            try
            {
                using (MySqlConnection connection =
                    new MySqlConnection(connectionString))
                {
                    connection.Open();
                    EnsureOrderTables(connection);

                    decimal total = BasketStore.Total;

                    // 1. Заголовок заказа
                    long orderId;
                    using (MySqlCommand cmd =
                        new MySqlCommand(
                            "INSERT INTO orders (customer_id, user_id, order_date, total_price) " +
                            "VALUES (@c, @u, NOW(), @t)", connection))
                    {
                        cmd.Parameters.AddWithValue("@c", customerId);
                        cmd.Parameters.AddWithValue("@u", userId);
                        cmd.Parameters.AddWithValue("@t", Math.Round(total));
                        cmd.ExecuteNonQuery();
                        orderId = cmd.LastInsertedId;
                    }

                    // 2. Позиции заказа + записи в Sale
                    foreach (BasketItem item in BasketStore.Items)
                    {
                        using (MySqlCommand cmd =
                            new MySqlCommand(
                                "INSERT INTO order_item (order_id, phone_id, quantity, price, total_price) " +
                                "VALUES (@o, @p, @q, @pr, @t)", connection))
                        {
                            cmd.Parameters.AddWithValue("@o", orderId);
                            cmd.Parameters.AddWithValue("@p", item.PhoneId);
                            cmd.Parameters.AddWithValue("@q", item.Qty);
                            cmd.Parameters.AddWithValue("@pr", item.Price);
                            cmd.Parameters.AddWithValue("@t", Math.Round(item.Sum));
                            cmd.ExecuteNonQuery();
                        }

                        using (MySqlCommand cmd =
                            new MySqlCommand(
                                "INSERT INTO Sale (phone_id, customer_id, quantity, total_price, user_id) " +
                                "VALUES (@p, @c, @q, @t, @u)", connection))
                        {
                            cmd.Parameters.AddWithValue("@p", item.PhoneId);
                            cmd.Parameters.AddWithValue("@c", customerId);
                            cmd.Parameters.AddWithValue("@q", item.Qty);
                            cmd.Parameters.AddWithValue("@t", Math.Round(item.Sum));
                            cmd.Parameters.AddWithValue("@u", userId);
                            cmd.ExecuteNonQuery();
                        }
                    }

                    MessageBox.Show(string.Format(
                        "Заказ №{0} оформлен!\nПокупатель: {1}\nТоваров: {2}\nСумма: {3} руб.",
                        orderId, customerName, BasketStore.Items.Count, total));

                    BasketStore.Clear();
                    LoadCart();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка оформления заказа: " + ex.Message);
            }
        }

        /// <summary>
        /// Создаёт таблицы заказов, если их ещё нет в базе.
        /// </summary>
        private void EnsureOrderTables(MySqlConnection connection)
        {
            using (MySqlCommand cmd =
                new MySqlCommand(
                    "CREATE TABLE IF NOT EXISTS orders (" +
                    "idOrder INT AUTO_INCREMENT PRIMARY KEY, " +
                    "customer_id INT NOT NULL, " +
                    "user_id INT NOT NULL, " +
                    "order_date DATETIME NOT NULL, " +
                    "total_price INT NOT NULL)", connection))
            {
                cmd.ExecuteNonQuery();
            }

            using (MySqlCommand cmd =
                new MySqlCommand(
                    "CREATE TABLE IF NOT EXISTS order_item (" +
                    "idItem INT AUTO_INCREMENT PRIMARY KEY, " +
                    "order_id INT NOT NULL, " +
                    "phone_id INT NOT NULL, " +
                    "quantity INT NOT NULL, " +
                    "price INT NOT NULL, " +
                    "total_price INT NOT NULL)", connection))
            {
                cmd.ExecuteNonQuery();
            }
        }

        // ---------------- ЧЕК (Word) ----------------

        /// <summary>Формирует товарный чек по товарам корзины.</summary>
        private void btnReceipt_Click(object sender, EventArgs e)
        {
            if (BasketStore.Items.Count == 0)
            {
                MessageBox.Show("Корзина пуста!");
                return;
            }

            try
            {
                Word.Application wordApp = new Word.Application();
                wordApp.Visible = true;
                Word.Document doc = wordApp.Documents.Add();

                // --- 1. ШАПКА ЧЕКА ---
                string customerName = BasketStore.Items[0].CustomerName;
                string orderNo = DateTime.Now.ToString("ddMMyyyy-HHmm");

                Word.Paragraph header = doc.Content.Paragraphs.Add();
                header.Range.Text = $"ТОВАРНЫЙ ЧЕК № {orderNo}\n" +
                                    $"Дата: {DateTime.Now:dd.MM.yyyy HH:mm}\n" +
                                    $"Покупатель: {customerName}\n\n";
                header.Alignment = Word.WdParagraphAlignment.wdAlignParagraphCenter;

                // --- 2. ТАБЛИЦА ---
                int rowCount = BasketStore.Items.Count;
                Word.Table table = doc.Tables.Add(doc.Content.Paragraphs.Add().Range, rowCount + 1, 4);

                table.Borders.InsideLineStyle = Word.WdLineStyle.wdLineStyleSingle;
                table.Borders.OutsideLineStyle = Word.WdLineStyle.wdLineStyleSingle;

                table.Cell(1, 1).Range.Text = "Наименование";
                table.Cell(1, 2).Range.Text = "Кол-во";
                table.Cell(1, 3).Range.Text = "Цена";
                table.Cell(1, 4).Range.Text = "Сумма";
                table.Rows[1].Range.Font.Bold = 1;

                // --- 3. ЗАПОЛНЕНИЕ ТОВАРОВ ---
                decimal totalSum = 0;

                for (int i = 0; i < rowCount; i++)
                {
                    BasketItem item = BasketStore.Items[i];
                    totalSum += item.Sum;

                    table.Cell(i + 2, 1).Range.Text = item.PhoneName;
                    table.Cell(i + 2, 2).Range.Text = item.Qty.ToString();
                    table.Cell(i + 2, 3).Range.Text = Math.Round(item.Price, 2).ToString();
                    table.Cell(i + 2, 4).Range.Text = Math.Round(item.Sum, 2).ToString();
                }

                // --- 4. ПОДВАЛ ЧЕКА ---
                Word.Paragraph footer = doc.Content.Paragraphs.Add();
                footer.Range.Text = $"\nИТОГО К ОПЛАТЕ: {totalSum} руб.\n\n" +
                                    $"Продавец: _________________\n\n" +
                                    $"Спасибо за покупку!";
                footer.Alignment = Word.WdParagraphAlignment.wdAlignParagraphCenter;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка Word: " + ex.Message);
            }
        }

        // ---------------- ВЫХОД ----------------

        private void btnExit_Click(object sender, EventArgs e)
        {
            Close();
        }
    }
}
