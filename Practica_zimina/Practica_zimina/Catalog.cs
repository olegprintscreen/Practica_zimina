using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using MySql.Data.MySqlClient;
using System.Data;

namespace Practica_zimina


{
    /// <summary>
    /// Витрина товаров (задание 05 УП.02).
    /// Товары из базы выводятся карточками в три колонки:
    /// изображение, информация о товаре и рассчитанная скидка.
    /// </summary>
    public partial class Catalog : Form
    {
        private readonly string _connectionString = DbConfig.ConnectionString;
        private readonly Panel _cardsPanel;
        private readonly Label _lblStatus;

        public Catalog()
        {
            InitializeComponent();

            _cardsPanel = new Panel();
            _cardsPanel.Location = new System.Drawing.Point(10, 48);
            _cardsPanel.Size = new Size(810, 395);
            _cardsPanel.AutoScroll = true;
            _cardsPanel.BackColor = Color.White;
            _cardsPanel.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(_cardsPanel);

            _lblStatus = new Label();
            _lblStatus.AutoSize = true;
            _lblStatus.Location = new System.Drawing.Point(18, 452);
            _lblStatus.Text = "";
            Controls.Add(_lblStatus);
        }

        // ---------------- ЗАГРУЗКА ТОВАРОВ ----------------

        private void Catalog_Load(object sender, EventArgs e)
        {
            LoadCatalog();
        }

        /// <summary>Загружает товары из базы и показывает их карточками.</summary>
        private void LoadCatalog()
        {
            _cardsPanel.Controls.Clear();

            List<ProductCard> products = new List<ProductCard>();

            try
            {
                using (MySqlConnection conn = new MySqlConnection(_connectionString))
                {
                    conn.Open();

                    string sql = @"
                        SELECT p.idPhone, m.name AS Model, b.name AS Brand, p.price, p.Stock_quantity,
                               p.phone_image, p.description
                        FROM Phone p
                        JOIN Model m ON p.model_id = m.idModel
                        JOIN Brand b ON p.brand_id = b.idBrand
                        ORDER BY p.idPhone";

                    bool hasDescription = true;
                    MySqlDataReader reader = null;
                    try
                    {
                        reader = new MySqlCommand(sql, conn).ExecuteReader();
                    }
                    catch (MySqlException)
                    {
                        // В старой базе может не быть колонки description — читаем без неё.
                        hasDescription = false;
                        sql = @"
                            SELECT p.idPhone, m.name AS Model, b.name AS Brand, p.price, p.Stock_quantity,
                                   p.phone_image
                            FROM Phone p
                            JOIN Model m ON p.model_id = m.idModel
                            JOIN Brand b ON p.brand_id = b.idBrand
                            ORDER BY p.idPhone";
                        reader = new MySqlCommand(sql, conn).ExecuteReader();
                    }

                    using (reader)
                    {
                        while (reader.Read())
                        {
                            ProductCard card = new ProductCard();
                            card.Id = Convert.ToInt32(reader["idPhone"]);
                            card.Model = Convert.ToString(reader["Model"]);
                            card.Brand = Convert.ToString(reader["Brand"]);
                            card.Price = Convert.ToDecimal(reader["price"]);
                            card.Stock = Convert.ToInt32(reader["Stock_quantity"]);

                            string description = "";
                            if (hasDescription)
                            {
                                object desc = reader["description"];
                                description = (desc == null || desc == DBNull.Value)
                                    ? ""
                                    : Convert.ToString(desc).Trim();
                            }
                            card.Description = description;
                            if (card.Description.Length == 0)
                                card.Description = "Смартфон " + card.Brand + " " + card.Model + ".";

                            object image = reader["phone_image"];
                            if (image != null && image != DBNull.Value)
                            {
                                byte[] bytes = (byte[])image;
                                if (bytes.Length > 0)
                                {
                                    try
                                    {
                                        using (MemoryStream stream = new MemoryStream(bytes))
                                            card.Image = Image.FromStream(stream);
                                    }
                                    catch
                                    {
                                        card.Image = null;
                                    }
                                }
                            }

                            card.Discount = CalculateDiscount(card.Stock);
                            products.Add(card);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки товаров: " + ex.Message,
                    "Витрина", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            BuildCards(products);
            _lblStatus.Text = "Товаров на витрине: " + products.Count;
        }

        /// <summary>
        /// Расчёт скидки по остатку товара на складе:
        /// больше 1000 штук — 20%, больше 500 — 15%, больше 200 — 10%,
        /// в остальных случаях скидка не применяется.
        /// </summary>
        public static decimal CalculateDiscount(int stock)
        {
            if (stock > 1000) return 0.20m;
            if (stock > 500) return 0.15m;
            if (stock > 200) return 0.10m;
            return 0m;
        }

        /// <summary>Размещает карточки товаров: макет из трёх колонок.</summary>
        private void BuildCards(List<ProductCard> products)
        {
            const int cardWidth = 780;
            const int cardHeight = 180;
            const int gap = 12;

            for (int i = 0; i < products.Count; i++)
            {
                Panel card = CreateCard(products[i], cardWidth, cardHeight);
                card.Location = new Point(gap, gap + i * (cardHeight + gap));
                card.Size = new Size(cardWidth, cardHeight);

                _cardsPanel.Controls.Add(card);
            }
        }

        /// <summary>
        /// Карточка товара по макету из задания: слева фотография,
        /// в центре сведения о товаре, справа размер скидки.
        /// </summary>
        private Panel CreateCard(ProductCard product, int cardWidth, int cardHeight)
        {
            Panel card = new Panel();
            card.BorderStyle = BorderStyle.FixedSingle;
            card.BackColor = Color.White;
            card.Size = new Size(cardWidth, cardHeight);

            const int padding = 10;
            const int photoWidth = 150;
            const int photoHeight = 155;
            const int discountWidth = 150;

            int infoX = padding + photoWidth + padding;
            int infoWidth = cardWidth - infoX - discountWidth - padding * 3;
            if (infoWidth < 120) infoWidth = 120;

            // --- 1. Левая колонка: фотография товара (или заглушка из ресурсов) ---
            Panel photoBox = new Panel();
            photoBox.Bounds = new Rectangle(padding, padding, photoWidth, photoHeight);
            photoBox.BorderStyle = BorderStyle.FixedSingle;
            photoBox.BackColor = Color.White;
            card.Controls.Add(photoBox);

            PictureBox picture = new PictureBox();
            picture.Dock = DockStyle.Fill;
            picture.SizeMode = PictureBoxSizeMode.Zoom;
            if (product.Image != null)
            {
                picture.Image = product.Image;
            }
            else
            {
                picture.Image = CreatePlaceholder();
                picture.SizeMode = PictureBoxSizeMode.CenterImage;
            }
            photoBox.Controls.Add(picture);

            // --- 2. Центральная колонка: сведения о товаре ---
            Label name = new Label();
            name.Bounds = new Rectangle(infoX, padding, infoWidth, 24);
            name.Font = new Font("Microsoft Sans Serif", 10F, FontStyle.Bold);
            name.Text = product.Model;
            card.Controls.Add(name);

            Label info = new Label();
            info.Bounds = new Rectangle(infoX, padding + 26, infoWidth, photoHeight - 26);
            info.Text = "Описание товара: " + product.Description + "\r\n" +
                        "Производитель: " + product.Brand + "\r\n" +
                        "Цена: " + product.Price.ToString("N0") + " руб.\r\n" +
                        "Остаток на складе: " + product.Stock + " шт.";
            card.Controls.Add(info);

            // --- 3. Правая колонка: размер скидки ---
            Panel discountBox = new Panel();
            discountBox.Bounds = new Rectangle(cardWidth - discountWidth - padding, padding,
                discountWidth, photoHeight);
            discountBox.BorderStyle = BorderStyle.FixedSingle;
            discountBox.BackColor = Color.White;
            card.Controls.Add(discountBox);

            Label discountTitle = new Label();
            discountTitle.Bounds = new Rectangle(0, 8, discountWidth, 40);
            discountTitle.TextAlign = ContentAlignment.MiddleCenter;
            discountTitle.Font = new Font("Microsoft Sans Serif", 9F, FontStyle.Bold);
            discountTitle.Text = "Размер\r\nскидки";
            discountBox.Controls.Add(discountTitle);

            Label discount = new Label();
            discount.Bounds = new Rectangle(0, 50, discountWidth, 100);
            discount.TextAlign = ContentAlignment.MiddleCenter;
            discount.Font = new Font("Microsoft Sans Serif", 12F, FontStyle.Bold);

            if (product.Discount > 0)
            {
                decimal newPrice = product.Price * (1 - product.Discount);
                discount.ForeColor = Color.Firebrick;
                discount.Text = (product.Discount * 100).ToString("0") + "%\r\n" +
                               "Цена: " + newPrice.ToString("N0") + " руб.";
            }
            else
            {
                discount.ForeColor = Color.DimGray;
                discount.Font = new Font("Microsoft Sans Serif", 9F, FontStyle.Regular);
                discount.Text = "Скидка\r\nне применяется";
            }
            discountBox.Controls.Add(discount);

            return card;
        }

        /// <summary>
        /// Заглушка на случай отсутствия изображения товара.
        /// </summary>
        private static Bitmap CreatePlaceholder()
        {
            // Заглушка берётся из ресурсов проекта (Resources/placeholder.png).
            try
            {
                System.Reflection.Assembly assembly = System.Reflection.Assembly.GetExecutingAssembly();
                using (Stream stream = assembly.GetManifestResourceStream("Practica_zimina.Resources.placeholder.png"))
                {
                    if (stream != null)
                    {
                        using (MemoryStream copy = new MemoryStream())
                        {
                            stream.CopyTo(copy);
                            copy.Position = 0;
                            using (Image img = Image.FromStream(copy))
                                return new Bitmap(img);
                        }
                    }
                }
            }
            catch
            {
                // Если ресурс недоступен — рисуем заглушку вручную.
            }

            Bitmap bitmap = new Bitmap(200, 100);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.Clear(Color.FromArgb(238, 238, 238));
                using (Pen pen = new Pen(Color.Gray))
                {
                    g.DrawRectangle(pen, 0, 0, bitmap.Width - 1, bitmap.Height - 1);
                }
                using (Font font = new Font("Microsoft Sans Serif", 10F))
                using (SolidBrush brush = new SolidBrush(Color.Gray))
                {
                    string text = "Нет изображения";
                    SizeF size = g.MeasureString(text, font);
                    g.DrawString(text, font, brush,
                        (bitmap.Width - size.Width) / 2,
                        (bitmap.Height - size.Height) / 2);
                }
            }
            return bitmap;
        }

        // ---------------- ВЫХОД ----------------

        private void btnExit_Click(object sender, EventArgs e)
        {
            Close();
        }

        /// <summary>Данные одной карточки товара.</summary>
        private class ProductCard
        {
            public int Id;
            public string Model = "";
            public string Brand = "";
            public string Description = "";
            public decimal Price;
            public int Stock;
            public decimal Discount;
            public Image Image;
        }
    }
}
