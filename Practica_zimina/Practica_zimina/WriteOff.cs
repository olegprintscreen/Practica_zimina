using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.Windows.Forms;
using MySql.Data.MySqlClient;

using Word = Microsoft.Office.Interop.Word;

namespace Practica_zimina


{
    /// <summary>
    /// Списание товаров (задание 06 УП.02).
    /// Формирует печатный «Акт о списании товаров», сохраняет его в базе
    /// и уменьшает остаток товара на складе.
    /// </summary>
    public partial class WriteOff : Form
    {
        private readonly string _connectionString = DbConfig.ConnectionString;
        private readonly DataTable _items = new DataTable();
        private readonly List<PhoneRow> _phones = new List<PhoneRow>();

        public WriteOff()
        {
            InitializeComponent();

            _items.Columns.Add("Наименование", typeof(string));
            _items.Columns.Add("Кол-во", typeof(int));
            _items.Columns.Add("Цена", typeof(decimal));
            _items.Columns.Add("Сумма", typeof(decimal));

            dgvItems.DataSource = _items;
            dgvItems.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvItems.ReadOnly = true;
            dgvItems.AllowUserToAddRows = false;
            dgvItems.AllowUserToDeleteRows = false;
            dgvItems.SelectionMode = DataGridViewSelectionMode.FullRowSelect;

            cmbReason.DropDownStyle = ComboBoxStyle.DropDown;
            cmbReason.Items.AddRange(new object[]
            {
                "Брак",
                "Повреждён при транспортировке",
                "Истёк срок годности",
                "Ненужный товар",
                "Несоответствие комплектации"
            });
            if (cmbReason.Items.Count > 0) cmbReason.SelectedIndex = 0;

            numQty.Maximum = 1000000;
            numQty.Minimum = 1;
            numQty.Value = 1;

            ApplyRights();
        }

        /// <summary>Списание доступно только товароведу и администратору.</summary>
        private void ApplyRights()
        {
            bool can = Session.CanWriteOff;
            btnAdd.Enabled = can;
            btnSave.Enabled = can;
            btnPrint.Enabled = can;
            numQty.Enabled = can;
            cmbReason.Enabled = can;
            dgvProducts.Enabled = can;

            if (!can)
            {
                lblInfo.Text = "Списание товаров доступно только товароведу и администратору.";
            }
        }

        private void WriteOff_Load(object sender, EventArgs e)
        {
            LoadProducts();
        }

        // ---------------- ЗАГРУЗКА ТОВАРОВ ----------------

        private void LoadProducts()
        {
            _phones.Clear();

            try
            {
                using (MySqlConnection conn = new MySqlConnection(_connectionString))
                {
                    conn.Open();

                    string sql = @"
                        SELECT p.idPhone, m.name AS Model, b.name AS Brand, p.price, p.Stock_quantity
                        FROM Phone p
                        JOIN Model m ON p.model_id = m.idModel
                        JOIN Brand b ON p.brand_id = b.idBrand
                        WHERE p.Stock_quantity > 0
                        ORDER BY m.name";

                    using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                    using (MySqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            PhoneRow row = new PhoneRow();
                            row.Id = Convert.ToInt32(reader["idPhone"]);
                            row.Name = Convert.ToString(reader["Brand"]) + " " + Convert.ToString(reader["Model"]);
                            row.Price = Convert.ToDecimal(reader["price"]);
                            row.Stock = Convert.ToInt32(reader["Stock_quantity"]);
                            _phones.Add(row);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки товаров: " + ex.Message,
                    "Списание", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            dgvProducts.Rows.Clear();
            foreach (PhoneRow row in _phones)
            {
                int index = dgvProducts.Rows.Add(row.Name, row.Price, row.Stock);

                // Идентификатор товара храним в самой строке таблицы —
                // так он не занимает отдельный столбец и не путает заголовки.
                dgvProducts.Rows[index].Tag = row.Id;
            }

            if (dgvProducts.Rows.Count > 0)
                dgvProducts.Rows[0].Selected = true;

            UpdateTotal();
        }

        // ---------------- РАБОТА С АКТОМ ----------------

        /// <summary>Добавляет выбранный товар в позиции акта.</summary>
        private void btnAdd_Click(object sender, EventArgs e)
        {
            DataGridViewRow selected = dgvProducts.CurrentRow;

            if (selected == null || selected.Tag == null)
            {
                MessageBox.Show("Выберите товар для списания!",
                    "Списание", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            int id = Convert.ToInt32(selected.Tag);
            PhoneRow phone = FindPhone(id);
            if (phone == null)
            {
                MessageBox.Show("Не удалось определить выбранный товар.",
                    "Списание", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int qty = (int)numQty.Value;
            if (qty > phone.Stock)
            {
                MessageBox.Show("Количество не может превышать остаток товара (" + phone.Stock + " шт.)!");
                return;
            }

            // Одна и та же позиция не должна дублироваться
            foreach (DataRow row in _items.Rows)
            {
                if (Convert.ToString(row["Наименование"]) == phone.Name)
                {
                    int already = Convert.ToInt32(row["Кол-во"]);
                    if (already + qty > phone.Stock)
                    {
                        MessageBox.Show("Суммарное количество превышает остаток товара (" +
                            phone.Stock + " шт.)!");
                        return;
                    }
                    row["Кол-во"] = already + qty;
                    row["Сумма"] = Convert.ToDecimal(row["Цена"]) * (already + qty);
                    UpdateTotal();
                    return;
                }
            }

            _items.Rows.Add(phone.Name, qty, Math.Round(phone.Price, 2),
                Math.Round(phone.Price * qty, 2));

            UpdateTotal();
        }

        /// <summary>Очищает позиции акта.</summary>
        private void btnClear_Click(object sender, EventArgs e)
        {
            _items.Clear();
            UpdateTotal();
        }

        private PhoneRow FindPhone(int id)
        {
            foreach (PhoneRow row in _phones)
                if (row.Id == id) return row;
            return null;
        }

        private decimal TotalSum()
        {
            decimal total = 0;
            foreach (DataRow row in _items.Rows)
                total += Convert.ToDecimal(row["Сумма"]);
            return total;
        }

        private void UpdateTotal()
        {
            lblTotal.Text = "Итого к списанию: " + TotalSum().ToString("N0") + " руб.";
        }

        /// <summary>
        /// Оформляет акт: сохраняет запись и позиции в базе,
        /// уменьшает остаток товара и формирует печатный документ.
        /// </summary>
        private void btnSave_Click(object sender, EventArgs e)
        {
            if (_items.Rows.Count == 0)
            {
                MessageBox.Show("Добавьте хотя бы один товар в акт!");
                return;
            }

            string reason = cmbReason.Text.Trim();
            if (string.IsNullOrWhiteSpace(reason))
            {
                MessageBox.Show("Укажите причину списания!");
                return;
            }

            string documentNo = "СП-" + DateTime.Now.ToString("yyyyMMdd-HHmm");
            int userId = Session.UserId > 0 ? Session.UserId : -1;
            decimal total = TotalSum();

            try
            {
                using (MySqlConnection conn = new MySqlConnection(_connectionString))
                {
                    conn.Open();

                    long writeOffId;
                    using (MySqlCommand cmd = new MySqlCommand(
                        "INSERT INTO WriteOff (user_id, writeoff_date, document_no, reason, total_sum) " +
                        "VALUES (@u, NOW(), @d, @r, @t)", conn))
                    {
                        cmd.Parameters.AddWithValue("@u", userId);
                        cmd.Parameters.AddWithValue("@d", documentNo);
                        cmd.Parameters.AddWithValue("@r", reason);
                        cmd.Parameters.AddWithValue("@t", total);
                        cmd.ExecuteNonQuery();
                        writeOffId = cmd.LastInsertedId;
                    }

                    foreach (DataRow row in _items.Rows)
                    {
                        string name = Convert.ToString(row["Наименование"]);
                        int qty = Convert.ToInt32(row["Кол-во"]);
                        decimal price = Convert.ToDecimal(row["Цена"]);
                        decimal sum = Convert.ToDecimal(row["Сумма"]);

                        PhoneRow phone = FindPhoneByName(name);
                        if (phone == null) continue;

                        using (MySqlCommand cmd = new MySqlCommand(
                            "INSERT INTO WriteOffItem (writeoff_id, phone_id, quantity, price, sum) " +
                            "VALUES (@w, @p, @q, @pr, @s)", conn))
                        {
                            cmd.Parameters.AddWithValue("@w", writeOffId);
                            cmd.Parameters.AddWithValue("@p", phone.Id);
                            cmd.Parameters.AddWithValue("@q", qty);
                            cmd.Parameters.AddWithValue("@pr", price);
                            cmd.Parameters.AddWithValue("@s", sum);
                            cmd.ExecuteNonQuery();
                        }

                        // Уменьшаем остаток товара на складе
                        using (MySqlCommand cmd = new MySqlCommand(
                            "UPDATE Phone SET Stock_quantity = Stock_quantity - @q WHERE idPhone = @p", conn))
                        {
                            cmd.Parameters.AddWithValue("@q", qty);
                            cmd.Parameters.AddWithValue("@p", phone.Id);
                            cmd.ExecuteNonQuery();
                        }
                    }

                    // Снимок позиций ДО очистки — иначе в документе акт будет пустым.
                    DataTable snapshot = _items.Copy();

                    MessageBox.Show(string.Format(
                        "Акт №{0} сохранён.\nПозиций: {1}\nСумма списания: {2} руб.\n" +
                        "Остатки товаров обновлены.",
                        documentNo, snapshot.Rows.Count, total),
                        "Списание", MessageBoxButtons.OK, MessageBoxIcon.Information);

                    _items.Clear();
                    LoadProducts();

                    // Формируем печатный документ по снимку позиций.
                    CreateWordAct(documentNo, reason, total, snapshot);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка оформления акта: " + ex.Message,
                    "Списание", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private PhoneRow FindPhoneByName(string name)
        {
            foreach (PhoneRow row in _phones)
                if (row.Name == name) return row;
            return null;
        }

        // ---------------- ПЕЧАТНЫЙ АКТ ----------------

        /// <summary>Создаёт документ «Акт о списании товаров» в Word.</summary>
        private void CreateWordAct(string documentNo, string reason, decimal total, DataTable rows)
        {
            try
            {
                Word.Application wordApp = new Word.Application();
                wordApp.Visible = true;
                Word.Document doc = wordApp.Documents.Add();

                Word.Paragraph header = doc.Content.Paragraphs.Add();
                header.Range.Text = "АКТ О СПИСАНИИ ТОВАРОВ";
                header.Alignment = Word.WdParagraphAlignment.wdAlignParagraphCenter;
                header.Range.Font.Bold = 1;
                header.Range.Font.Size = 14;

                Word.Paragraph docNo = doc.Content.Paragraphs.Add();
                docNo.Range.Text = "№ " + documentNo + " от " + DateTime.Now.ToString("dd.MM.yyyy");
                docNo.Alignment = Word.WdParagraphAlignment.wdAlignParagraphLeft;

                Word.Paragraph info = doc.Content.Paragraphs.Add();
                info.Range.Text = "Причина списания: " + reason + "\r\n" +
                                  "Ответственный: " + (string.IsNullOrEmpty(Session.Fio) ? Session.Login : Session.Fio) + "\r\n";

                int rowCount = rows == null ? 0 : rows.Rows.Count;
                Word.Table table = doc.Tables.Add(doc.Content.Paragraphs.Add().Range, rowCount + 1, 5);

                table.Borders.InsideLineStyle = Word.WdLineStyle.wdLineStyleSingle;
                table.Borders.OutsideLineStyle = Word.WdLineStyle.wdLineStyleSingle;

                table.Cell(1, 1).Range.Text = "Наименование";
                table.Cell(1, 2).Range.Text = "Кол-во";
                table.Cell(1, 3).Range.Text = "Цена";
                table.Cell(1, 4).Range.Text = "Сумма";
                table.Cell(1, 5).Range.Text = "Причина";
                table.Rows[1].Range.Font.Bold = 1;
                table.Rows[1].Range.ParagraphFormat.Alignment = Word.WdParagraphAlignment.wdAlignParagraphCenter;
                table.Rows[1].HeadingFormat = -1;

                for (int i = 0; i < rowCount; i++)
                {
                    DataRow row = rows.Rows[i];
                    table.Cell(i + 2, 1).Range.Text = Convert.ToString(row["Наименование"]);
                    table.Cell(i + 2, 2).Range.Text = Convert.ToString(row["Кол-во"]);
                    table.Cell(i + 2, 3).Range.Text = Math.Round(Convert.ToDecimal(row["Цена"]), 2).ToString();
                    table.Cell(i + 2, 4).Range.Text = Math.Round(Convert.ToDecimal(row["Сумма"]), 2).ToString();
                    table.Cell(i + 2, 5).Range.Text = reason;
                }

                Word.Paragraph totalP = doc.Content.Paragraphs.Add();
                totalP.Range.Text = "\r\nИТОГО К СПИСАНИЮ: " + total.ToString("N2") + " руб.";
                totalP.Alignment = Word.WdParagraphAlignment.wdAlignParagraphRight;
                totalP.Range.Font.Bold = 1;

                Word.Paragraph footer = doc.Content.Paragraphs.Add();
                footer.Range.Text = "\r\n\r\nТоваровед: _________________\r\n\r\n" +
                                    "Главный бухгалтер: _________________";
                footer.Alignment = Word.WdParagraphAlignment.wdAlignParagraphLeft;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка создания документа Word: " + ex.Message,
                    "Списание", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>Печать акта (без участия Word).</summary>
        private void btnPrint_Click(object sender, EventArgs e)
        {
            if (_items.Rows.Count == 0)
            {
                MessageBox.Show("Добавьте хотя бы один товар в акт!");
                return;
            }

            try
            {
                using (PrintDialog dialog = new PrintDialog())
                {
                    dialog.Document = new ActPrintDocument(
                        "СП-" + DateTime.Now.ToString("yyyyMMdd-HHmm"),
                        cmbReason.Text.Trim(), _items, TotalSum(),
                        string.IsNullOrEmpty(Session.Fio) ? Session.Login : Session.Fio);

                    if (dialog.ShowDialog() == DialogResult.OK)
                    {
                        dialog.Document.Print();
                        MessageBox.Show("Акт отправлен на печать.", "Печать",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка печати: " + ex.Message,
                    "Печать", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnExit_Click(object sender, EventArgs e)
        {
            Close();
        }

        /// <summary>Данные одной строки справочника товаров.</summary>
        private class PhoneRow
        {
            public int Id;
            public string Name = "";
            public decimal Price;
            public int Stock;
        }

        /// <summary>Печатная форма акта о списании.</summary>
        private class ActPrintDocument : PrintDocument
        {
            private readonly string _documentNo;
            private readonly string _reason;
            private readonly DataTable _items;
            private readonly decimal _total;
            private readonly string _responsible;

            public ActPrintDocument(string documentNo, string reason, DataTable items,
                decimal total, string responsible)
            {
                _documentNo = documentNo;
                _reason = reason;
                _items = items;
                _total = total;
                _responsible = responsible;
            }

            protected override void OnPrintPage(PrintPageEventArgs e)
            {
                Graphics g = e.Graphics;
                float y = 40;

                using (Font titleFont = new Font("Times New Roman", 14F, FontStyle.Bold))
                using (Font textFont = new Font("Times New Roman", 11F))
                {
                    g.DrawString("АКТ О СПИСАНИИ ТОВАРОВ", titleFont, Brushes.Black, 180, y);
                    y += 26;

                    g.DrawString("№ " + _documentNo + " от " + DateTime.Now.ToString("dd.MM.yyyy"),
                        textFont, Brushes.Black, 60, y);
                    y += 22;

                    g.DrawString("Причина списания: " + _reason, textFont, Brushes.Black, 60, y);
                    y += 20;
                    g.DrawString("Ответственный: " + _responsible, textFont, Brushes.Black, 60, y);
                    y += 26;

                    g.DrawString("Наименование", textFont, Brushes.Black, 60, y);
                    g.DrawString("Кол-во", textFont, Brushes.Black, 380, y);
                    g.DrawString("Цена", textFont, Brushes.Black, 460, y);
                    g.DrawString("Сумма", textFont, Brushes.Black, 560, y);
                    g.DrawString("Причина", textFont, Brushes.Black, 640, y);
                    y += 20;

                    foreach (DataRow row in _items.Rows)
                    {
                        g.DrawString(Convert.ToString(row["Наименование"]), textFont, Brushes.Black, 60, y);
                        g.DrawString(Convert.ToString(row["Кол-во"]), textFont, Brushes.Black, 380, y);
                        g.DrawString(Math.Round(Convert.ToDecimal(row["Цена"]), 2).ToString(),
                            textFont, Brushes.Black, 460, y);
                        g.DrawString(Math.Round(Convert.ToDecimal(row["Сумма"]), 2).ToString(),
                            textFont, Brushes.Black, 560, y);
                        g.DrawString(_reason, textFont, Brushes.Black, 640, y);
                        y += 20;
                    }

                    y += 10;
                    g.DrawString("ИТОГО К СПИСАНИЮ: " + _total.ToString("N2") + " руб.",
                        titleFont, Brushes.Black, 60, y);
                    y += 40;

                    g.DrawString("Товаровед: _________________", textFont, Brushes.Black, 60, y);
                    g.DrawString("Главный бухгалтер: _________________", textFont, Brushes.Black, 60, y + 24);
                }
            }
        }
    }
}
