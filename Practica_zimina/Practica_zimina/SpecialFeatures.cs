using MySql.Data.MySqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Practica_zimina
{
    /// <summary>
    /// Специальные возможности (ТЗ):
    /// импорт данных, экспорт данных и резервное копирование базы.
    /// Каждая операция завершается сообщением об успехе или об ошибке.
    /// </summary>
    public partial class SpecialFeatures : Form
    {
        string connectionString = DbConfig.ConnectionString;

        public SpecialFeatures()
        {
            InitializeComponent();

            button1.Click += new EventHandler(btnImport_Click);
            button2.Click += new EventHandler(btnExport_Click);
            button3.Click += new EventHandler(btnBackup_Click);
            button4.Click += new EventHandler(btnExit_Click);
        }

        // --- ИМПОРТ: товары из CSV (Модель;Бренд;Цена;Кол-во;Поставщик) ---
        private void btnImport_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "Выбор файла для импорта";
                dlg.Filter = "CSV файлы|*.csv;*.txt|Текстовые файлы|*.txt|Все файлы|*.*";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                int added = 0;
                int skipped = 0;

                try
                {
                    using (MySqlConnection conn = new MySqlConnection(connectionString))
                    {
                        conn.Open();

                        // Загружаем справочники, чтобы понимать названия
                        Dictionary<string, int> models = LoadDict(conn, "Model", "name", "idModel");
                        Dictionary<string, int> brands = LoadDict(conn, "Brand", "name", "idBrand");
                        Dictionary<string, int> suppliers = LoadDict(conn, "Supplier", "name", "idSupplier");

                        string[] lines = File.ReadAllLines(dlg.FileName, Encoding.UTF8);

                        foreach (string raw in lines)
                        {
                            if (string.IsNullOrWhiteSpace(raw)) continue;

                            string[] parts = raw.Split(';');
                            if (parts.Length < 5) { skipped++; continue; }

                            string model = parts[0].Trim();
                            string brand = parts[1].Trim();
                            decimal price;
                            int qty;
                            string supplier = parts[4].Trim();

                            if (!decimal.TryParse(parts[2].Trim().Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out price)) { skipped++; continue; }
                            if (!int.TryParse(parts[3].Trim(), out qty)) { skipped++; continue; }

                            int modelId, brandId, supplierId;
                            if (!models.TryGetValue(model.ToLowerInvariant(), out modelId)) { skipped++; continue; }
                            if (!brands.TryGetValue(brand.ToLowerInvariant(), out brandId)) { skipped++; continue; }
                            if (!suppliers.TryGetValue(supplier.ToLowerInvariant(), out supplierId)) { skipped++; continue; }

                            using (MySqlCommand cmd = new MySqlCommand(
                                "INSERT INTO Phone (model_id, brand_id, price, Stock_quantity, supplier_id) " +
                                "VALUES (@m, @b, @p, @q, @s)", conn))
                            {
                                cmd.Parameters.AddWithValue("@m", modelId);
                                cmd.Parameters.AddWithValue("@b", brandId);
                                cmd.Parameters.AddWithValue("@p", price);
                                cmd.Parameters.AddWithValue("@q", qty);
                                cmd.Parameters.AddWithValue("@s", supplierId);
                                cmd.ExecuteNonQuery();
                            }
                            added++;
                        }
                    }

                    MessageBox.Show("Импорт завершён.\nДобавлено записей: " + added +
                        "\nПропущено строк: " + skipped,
                        "Импорт", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка импорта: " + ex.Message,
                        "Импорт", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        // --- ЭКСПОРТ: товары в CSV ---
        private void btnExport_Click(object sender, EventArgs e)
        {
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = "Сохранение экспорта";
                dlg.Filter = "CSV файлы|*.csv";
                dlg.FileName = "export_products_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".csv";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    using (MySqlConnection conn = new MySqlConnection(connectionString))
                    {
                        conn.Open();
                        string query = @"
                            SELECT m.name, b.name, p.price, p.Stock_quantity, s.name
                            FROM Phone p
                            JOIN Model m ON p.model_id = m.idModel
                            JOIN Brand b ON m.brand_id = b.idBrand
                            JOIN Supplier s ON p.supplier_id = s.idSupplier";

                        using (MySqlDataAdapter da = new MySqlDataAdapter(query, conn))
                        {
                            DataTable table = new DataTable();
                            da.Fill(table);

                            StringBuilder sb = new StringBuilder();
                            sb.AppendLine("Модель;Бренд;Цена;Кол-во;Поставщик");
                            foreach (DataRow r in table.Rows)
                            {
                                sb.AppendLine(string.Join(";", new string[]
                                {
                                    r[0].ToString(), r[1].ToString(),
                                    r[2].ToString(), r[3].ToString(), r[4].ToString()
                                }));
                            }
                            File.WriteAllText(dlg.FileName, sb.ToString(), Encoding.UTF8);
                        }
                    }

                    MessageBox.Show("Экспорт выполнен успешно.\nФайл: " + dlg.FileName,
                        "Экспорт", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка экспорта: " + ex.Message,
                        "Экспорт", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        // --- РЕЗЕРВНОЕ КОПИРОВАНИЕ: SQL-дамп основных таблиц ---
        private void btnBackup_Click(object sender, EventArgs e)
        {
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = "Сохранение резервной копии";
                dlg.Filter = "SQL файлы|*.sql";
                dlg.FileName = "backup_shopdb_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".sql";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    string[] tables = { "Brand", "Model", "Supplier", "Phone", "Customer", "User", "Role", "Sale" };

                    using (MySqlConnection conn = new MySqlConnection(connectionString))
                    {
                        conn.Open();

                        using (StringWriter sw = new StringWriter())
                        {
                            sw.WriteLine("-- Резервная копия базы shopdb");
                            sw.WriteLine("-- Создано: " + DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss"));
                            sw.WriteLine();

                            foreach (string table in tables)
                            {
                                // Проверяем, есть ли таблица
                                using (MySqlCommand chk = new MySqlCommand(
                                    "SELECT COUNT(*) FROM information_schema.TABLES " +
                                    "WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @t", conn))
                                {
                                    chk.Parameters.AddWithValue("@t", table);
                                    if (Convert.ToInt32(chk.ExecuteScalar()) == 0) continue;
                                }

                                sw.WriteLine("-- ---------- Таблица: " + table + " ----------");
                                sw.WriteLine("DELETE FROM `" + table + "`;");

                                using (MySqlCommand cmd = new MySqlCommand("SELECT * FROM `" + table + "`", conn))
                                using (MySqlDataReader reader = cmd.ExecuteReader())
                                {
                                    while (reader.Read())
                                    {
                                        List<string> values = new List<string>();
                                        for (int i = 0; i < reader.FieldCount; i++)
                                        {
                                            if (reader.IsDBNull(i)) { values.Add("NULL"); continue; }
                                            string v = reader.GetValue(i).ToString();
                                            values.Add("'" + v.Replace("\\", "\\\\").Replace("'", "''") + "'");
                                        }
                                        sw.WriteLine("INSERT INTO `" + table + "` VALUES (" + string.Join(",", values) + ");");
                                    }
                                }
                                sw.WriteLine();
                            }

                            File.WriteAllText(dlg.FileName, sw.ToString(), Encoding.UTF8);
                        }
                    }

                    MessageBox.Show("Резервная копия создана.\nФайл: " + dlg.FileName,
                        "Резервное копирование", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка резервного копирования: " + ex.Message,
                        "Резервное копирование", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void btnExit_Click(object sender, EventArgs e)
        {
            Ui.ReturnToMenu(this);
        }

        /// <summary>
        /// Загружает справочник в словарь «название (в нижнем регистре) → ID».
        /// </summary>
        private static Dictionary<string, int> LoadDict(MySqlConnection conn, string table,
            string nameColumn, string idColumn)
        {
            Dictionary<string, int> dict = new Dictionary<string, int>();
            using (MySqlCommand cmd = new MySqlCommand(
                "SELECT `" + idColumn + "`, `" + nameColumn + "` FROM `" + table + "`", conn))
            using (MySqlDataReader reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    string name = Convert.ToString(reader[nameColumn]).Trim().ToLowerInvariant();
                    if (!dict.ContainsKey(name))
                        dict[name] = Convert.ToInt32(reader[idColumn]);
                }
            }
            return dict;
        }
    }
}
