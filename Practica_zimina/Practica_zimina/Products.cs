using MySql.Data.MySqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Practica_zimina
{
    public partial class Products : Form
    {
        string connectionString = DbConfig.ConnectionString;

        // Переменная для хранения ID выбранного товара (для редактирования и удаления)
        private int _selectedPhoneId = -1;

        // Все загруженные товары (без учёта текста поиска).
        // Живой поиск фильтрует именно этот список — БД не дёргается на каждое нажатие.
        private List<ProductRow> _allProducts = new List<ProductRow>();

        // Отфильтрованные товары (после поиска/фильтров) — из них берётся текущая страница
        private List<ProductRow> _filteredProducts = new List<ProductRow>();

        // Задержка перед фильтрацией, чтобы не перерисовывать таблицу на каждую букву
        private readonly System.Windows.Forms.Timer _searchTimer = new System.Windows.Forms.Timer() { Interval = 150 };

        // Флаг, чтобы комбобоксы не перезапрашивали данные при первичной загрузке
        private bool _loading;

        // Пагинация
        private const int PageSize = 20;
        private int _page = 1;
        private int _pageCount = 1;

        // Выбранный файл-рисунок товара (не сохранённый в БД)
        private string _pendingImagePath = null;

        // Байты выбранного рисунка (для записи в phone.phone_image)
        private byte[] _pendingImageBytes = null;

        // Хеши уже загруженных рисунков — чтобы не вставить одну картинку дважды
        private HashSet<string> _imageHashes = new HashSet<string>();

        // Хеш текущего выбранного (ещё не сохранённого) рисунка
        private string _pendingImageHash = null;

        // ComboBox с рисунками товаров (собственная отрисовка)
        private ComboBox _cmbImage;

        // Элемент списка рисунков: подпись + байты + миниатюра
        private class ImageItem
        {
            public string Title;
            public byte[] Bytes;
            public Image Thumb;
            public string Hash;

            public override string ToString() { return Title; }
        }

        // Строка подключения к БД (общая для всех форм)
        internal static string ConnectionString
        {
            get { return AppSettings.ConnectionString; }
        }

        // Элементы пагинации (создаются кодом, чтобы не править дизайнер)
        private Button _btnPrevPage;
        private Button _btnNextPage;
        private Label _lblPageInfo;
        private ComboBox _cmbSupplierFilter;

        // Одна строка товара
        private class ProductRow
        {
            public long Id;
            public string Model;
            public string Brand;
            public decimal Price;
            public int Stock;
            public string Supplier;
            public byte[] Image;      // рисунок товара (phone.phone_image)
            public string ImageHash;  // SHA-256 рисунка — защита от дублей
        }

        public Products()
        {
            InitializeComponent();

            // Живой поиск: подписываемся на ввод в поле поиска
            txtSearch.TextChanged += new EventHandler(txtSearch_TextChanged);
            txtSearch.KeyDown += new KeyEventHandler(txtSearch_KeyDown);

            _searchTimer.Tick += new EventHandler(_searchTimer_Tick);

            // Фильтр по поставщику (в дизайнере был только фильтр по бренду)
            _cmbSupplierFilter = new ComboBox();
            _cmbSupplierFilter.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbSupplierFilter.Location = new Point(880, 18);
            _cmbSupplierFilter.Size = new Size(179, 24);
            _cmbSupplierFilter.SelectedIndexChanged += new EventHandler(cmbFilter_SelectedIndexChanged);
            Controls.Add(_cmbSupplierFilter);

            Label lblSup = Ui.MakeLabel("Поставщик", 880, 0);
            Controls.Add(lblSup);

            // Элементы пагинации
            _btnPrevPage = Ui.MakeButton("◀ Назад", 17, 560, 100);
            _btnPrevPage.Click += (s, e) => { _page--; ShowPage(); };
            Controls.Add(_btnPrevPage);

            _btnNextPage = Ui.MakeButton("Вперёд ▶", 125, 560, 100);
            _btnNextPage.Click += (s, e) => { _page++; ShowPage(); };
            Controls.Add(_btnNextPage);

            _lblPageInfo = Ui.MakeLabel("Стр. 1 из 1", 240, 565);
            Controls.Add(_lblPageInfo);

            // Условное форматирование: остаток < 2 — строка красная
            dgvProducts.CellFormatting += dgvProducts_CellFormatting;

            // Кнопка «Добавить рисунок»

            // ComboBox с рисунками: превью выбранной картинки + список загруженных
            _cmbImage = new ComboBox();
            _cmbImage.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbImage.DrawMode = DrawMode.OwnerDrawFixed;
            _cmbImage.ItemHeight = 20;
            _cmbImage.Location = new Point(490, 556);
            _cmbImage.Size = new Size(330, 28);
            _cmbImage.DrawItem += cmbImage_DrawItem;
            _cmbImage.SelectedIndexChanged += cmbImage_SelectedIndexChanged;
            Controls.Add(_cmbImage);

            Label lblImg = Ui.MakeLabel("Рисунок товара", 490, 538);
            Controls.Add(lblImg);
        }

        private void Products_Load(object sender, EventArgs e)
        {
            // Настраиваем таблицу
            SetupDataGridView();

            // Сквозная нумерация записей (с учётом постраничной выдачи)
            Ui.EnableRowNumbering(dgvProducts, i => (_page - 1) * PageSize + i + 1);

            // Загружаем данные при открытии формы
            _loading = true;
            try
            {
                LoadComboBoxes();
            }
            finally
            {
                _loading = false;
            }

            LoadProducts();
            ApplyRoleRights();
        }

        /// <summary>
        /// Права роли: Администратор, Товаровед — полный CRUD,
        /// Кассир — только просмотр и поиск.
        /// </summary>
        private void ApplyRoleRights()
        {
            bool canEdit = Session.CanEdit("products");
            btnAdd.Enabled = canEdit;
            btnEdit.Enabled = canEdit;
            btnDelete.Enabled = canEdit;
            cmbModel.Enabled = canEdit;
            cmbBrand.Enabled = canEdit;
            cmbSupplier.Enabled = canEdit;
            txtPrice.Enabled = canEdit;
            numQuantity.Enabled = canEdit;
            button6.Enabled = canEdit; // добавление рисунка

            if (!canEdit)
                lblSearchStatus.Text = lblSearchStatus.Text + " (режим просмотра)";
        }

        // --- 1. НАСТРОЙКА ТАБЛИЦЫ ---
        private void SetupDataGridView()
        {
            dgvProducts.AutoGenerateColumns = false;
            dgvProducts.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvProducts.MultiSelect = false;
            dgvProducts.ReadOnly = true;
            dgvProducts.AllowUserToAddRows = false;
            dgvProducts.RowHeadersVisible = false;

            // Очищаем колонки, если они были заданы в дизайнере
            dgvProducts.Columns.Clear();

            // Добавляем колонки
            dgvProducts.Columns.Add(new DataGridViewTextBoxColumn { Name = "idPhone", Visible = false }); // Скрытая колонка
            dgvProducts.Columns.Add(new DataGridViewTextBoxColumn { Name = "Model", HeaderText = "Модель", Width = 150 });
            dgvProducts.Columns.Add(new DataGridViewTextBoxColumn { Name = "Brand", HeaderText = "Бренд", Width = 100 });
            dgvProducts.Columns.Add(new DataGridViewTextBoxColumn { Name = "Price", HeaderText = "Цена", Width = 90 });
            dgvProducts.Columns.Add(new DataGridViewTextBoxColumn { Name = "Stock_quantity", HeaderText = "Кол-во", Width = 70 });
            dgvProducts.Columns.Add(new DataGridViewTextBoxColumn { Name = "Supplier", HeaderText = "Поставщик", Width = 160 });
            dgvProducts.Columns.Add(new DataGridViewImageColumn { Name = "Image", HeaderText = "Рисунок", Width = 70 });
        }

        // --- 2. ЗАГРУЗКА ДАННЫХ ---
        private void LoadProducts(string searchQuery = "", string sortBy = "", string filterBy = "")
        {
            try
            {
                using (MySqlConnection conn = new MySqlConnection(connectionString))
                {
                    conn.Open();

                    // Базовый запрос
                    string sql = @"
                        SELECT p.idPhone, m.name AS Model, b.name AS Brand,
                               p.price, p.Stock_quantity, s.name AS Supplier,
                               p.phone_image
                        FROM Phone p
                        JOIN Model m ON p.model_id = m.idModel
                        JOIN Brand b ON m.brand_id = b.idBrand
                        JOIN Supplier s ON p.supplier_id = s.idSupplier
                        WHERE 1=1"; // 1=1 нужно для удобного добавления условий

                    // Добавляем фильтрацию по бренду
                    if (!string.IsNullOrEmpty(filterBy) && filterBy != "Все")
                        sql += " AND b.name = @filter";

                    // Добавляем сортировку
                    if (!string.IsNullOrEmpty(sortBy))
                    {
                        if (sortBy == "Цена (по возрастанию)") sql += " ORDER BY p.price ASC";
                        else if (sortBy == "Цена (по убыванию)") sql += " ORDER BY p.price DESC";
                        else if (sortBy == "Количество (по возрастанию)") sql += " ORDER BY p.Stock_quantity ASC";
                        else if (sortBy == "Количество (по убыванию)") sql += " ORDER BY p.Stock_quantity DESC";
                    }
                    else
                    {
                        sql += " ORDER BY p.idPhone DESC"; // По умолчанию новые сверху
                    }

                    using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                    {
                        if (!string.IsNullOrEmpty(filterBy) && filterBy != "Все")
                            cmd.Parameters.AddWithValue("@filter", filterBy);

                        using (MySqlDataReader reader = cmd.ExecuteReader())
                        {
                            // Сначала читаем все товары в память...
                            _allProducts.Clear();
                            while (reader.Read())
                            {
                                ProductRow row = new ProductRow();
                                row.Id = Convert.ToInt64(reader["idPhone"]);
                                row.Model = Convert.ToString(reader["Model"]);
                                row.Brand = Convert.ToString(reader["Brand"]);
                                row.Price = Convert.ToDecimal(reader["price"]);
                                row.Stock = Convert.ToInt32(reader["Stock_quantity"]);
                                row.Supplier = Convert.ToString(reader["Supplier"]);

                                // Рисунок товара из phone.phone_image
                                if (reader["phone_image"] != null && reader["phone_image"] != DBNull.Value)
                                {
                                    byte[] bytes = (byte[])reader["phone_image"];
                                    if (bytes.Length > 0)
                                    {
                                        row.Image = bytes;
                                        row.ImageHash = ImageHelper.ComputeHash(bytes);
                                    }
                                }

                                _allProducts.Add(row);
                            }

                            // Хеши рисунков из базы — чтобы нельзя было вставить одну картинку дважды
                            _imageHashes.Clear();
                            foreach (ProductRow pr in _allProducts)
                                if (!string.IsNullOrEmpty(pr.ImageHash))
                                    _imageHashes.Add(pr.ImageHash);

                            if (!string.IsNullOrEmpty(_pendingImageHash))
                                _imageHashes.Add(_pendingImageHash);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки товаров: " + ex.Message);
            }

            // ...а в таблицу выводим только те, что подходят под текущий поиск
            ApplyLiveFilter(searchQuery);
        }

        private void LoadComboBoxes()
        {
            try
            {
                using (MySqlConnection conn = new MySqlConnection(connectionString))
                {
                    conn.Open();

                    // Загрузка Брендов (для фильтрации и для нижней панели)
                    MySqlDataAdapter daBrand = new MySqlDataAdapter("SELECT idBrand, name FROM Brand", conn);
                    DataTable dtBrand = new DataTable();
                    daBrand.Fill(dtBrand);
                    cmbBrand.DataSource = dtBrand.Copy();
                    cmbBrand.DisplayMember = "name";
                    cmbBrand.ValueMember = "idBrand";

                    // Загрузка Моделей
                    MySqlDataAdapter daModel = new MySqlDataAdapter("SELECT idModel, name FROM Model", conn);
                    DataTable dtModel = new DataTable();
                    daModel.Fill(dtModel);
                    cmbModel.DataSource = dtModel;
                    cmbModel.DisplayMember = "name";
                    cmbModel.ValueMember = "idModel";

                    // Загрузка Поставщиков
                    MySqlDataAdapter daSupp = new MySqlDataAdapter("SELECT idSupplier, name FROM Supplier", conn);
                    DataTable dtSupp = new DataTable();
                    daSupp.Fill(dtSupp);
                    cmbSupplier.DataSource = dtSupp.Copy();
                    cmbSupplier.DisplayMember = "name";
                    cmbSupplier.ValueMember = "idSupplier";

                    // Фильтр по поставщику (с пунктом "Все")
                    DataTable dtSupFilter = dtSupp.Copy();
                    DataRow rowS = dtSupFilter.NewRow();
                    rowS["idSupplier"] = 0;
                    rowS["name"] = "Все";
                    dtSupFilter.Rows.InsertAt(rowS, 0);
                    _cmbSupplierFilter.DataSource = dtSupFilter;
                    _cmbSupplierFilter.DisplayMember = "name";
                    _cmbSupplierFilter.ValueMember = "idSupplier";
                    _cmbSupplierFilter.SelectedIndex = 0;

                    // Заполняем ComboBox фильтрации брендов (добавляем пункт "Все")
                    DataTable dtFilter = dtBrand.Copy();
                    DataRow row = dtFilter.NewRow();
                    row["idBrand"] = 0;
                    row["name"] = "Все";
                    dtFilter.Rows.InsertAt(row, 0);
                    cmbFilter.DataSource = dtFilter;
                    cmbFilter.DisplayMember = "name";
                    cmbFilter.ValueMember = "idBrand";

                    // Заполняем ComboBox сортировки
                    cmbSort.Items.Clear();
                    cmbSort.Items.Add("По умолчанию");
                    cmbSort.Items.Add("Цена (по возрастанию)");
                    cmbSort.Items.Add("Цена (по убыванию)");
                    cmbSort.Items.Add("Количество (по возрастанию)");
                    cmbSort.Items.Add("Количество (по убыванию)");
                    cmbSort.SelectedIndex = 0;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки списков: " + ex.Message);
            }
        }

        // --- ЖИВОЙ ПОИСК ---

        /// <summary>
        /// Ввод в поле поиска: запускаем фильтрацию с небольшой задержкой,
        /// чтобы таблица не перерисовывалась на каждую букву.
        /// </summary>
        private void txtSearch_TextChanged(object sender, EventArgs e)
        {
            if (_searchTimer.Enabled) _searchTimer.Stop();
            _searchTimer.Start();
        }

        private void _searchTimer_Tick(object sender, EventArgs e)
        {
            _searchTimer.Stop();
            ApplyLiveFilter(txtSearch.Text);
        }

        /// <summary>
        /// Показывает в таблице только те товары, которые подходят под запрос.
        /// По ТЗ поиск идёт по названию модели «с начала поля»; дополнительно
        /// учитываются бренд и поставщик. Несколько слов через пробел = "И".
        /// </summary>
        private void ApplyLiveFilter(string query)
        {
            string searchText = (query ?? string.Empty).Trim();
            string[] words = searchText
                .Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(w => w.ToLowerInvariant())
                .ToArray();

            string brandFilter = cmbFilter.Text;
            string supplierFilter = _cmbSupplierFilter.Text;

            _filteredProducts.Clear();

            foreach (ProductRow row in _allProducts)
            {
                if (brandFilter != "Все" && !string.IsNullOrEmpty(brandFilter)
                    && !string.Equals(row.Brand, brandFilter, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (supplierFilter != "Все" && !string.IsNullOrEmpty(supplierFilter)
                    && !string.Equals(row.Supplier, supplierFilter, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (words.Length == 0 || Matches(row, words))
                    _filteredProducts.Add(row);
            }

            // Сортировка применяется к отфильтрованному списку
            string sort = cmbSort.Text;
            if (sort == "Цена (по возрастанию)") _filteredProducts = _filteredProducts.OrderBy(r => r.Price).ToList();
            else if (sort == "Цена (по убыванию)") _filteredProducts = _filteredProducts.OrderByDescending(r => r.Price).ToList();
            else if (sort == "Количество (по возрастанию)") _filteredProducts = _filteredProducts.OrderBy(r => r.Stock).ToList();
            else if (sort == "Количество (по убыванию)") _filteredProducts = _filteredProducts.OrderByDescending(r => r.Stock).ToList();

            _pageCount = Math.Max(1, (int)Math.Ceiling(_filteredProducts.Count / (double)PageSize));
            if (_page > _pageCount) _page = _pageCount;
            if (_page < 1) _page = 1;

            ShowPage();
        }

        /// <summary>
        /// Проверяет, что все слова запроса нашлись: по модели — с начала строки,
        /// по бренду и поставщику — в любом месте.
        /// </summary>
        private static bool Matches(ProductRow row, string[] words)
        {
            string model = (row.Model ?? "").ToLowerInvariant();
            string brand = (row.Brand ?? "").ToLowerInvariant();
            string supplier = (row.Supplier ?? "").ToLowerInvariant();

            foreach (string w in words)
            {
                bool byModel = model.StartsWith(w, StringComparison.Ordinal);
                bool byBrand = brand.Contains(w);
                bool bySupplier = supplier.Contains(w);
                if (!byModel && !byBrand && !bySupplier) return false;
            }
            return true;
        }

        /// <summary>
        /// Выводит текущую страницу таблицы.
        /// </summary>
        private void ShowPage()
        {
            dgvProducts.Rows.Clear();

            int start = (_page - 1) * PageSize;
            int end = Math.Min(start + PageSize, _filteredProducts.Count);

            for (int i = start; i < end; i++)
            {
                ProductRow row = _filteredProducts[i];
                int idx = dgvProducts.Rows.Add(
                    row.Id, row.Model, row.Brand, row.Price, row.Stock, row.Supplier);
                dgvProducts.Rows[idx].Tag = row.Id;

                // Миниатюра рисунка товара в колонке «Рисунок»
                if (row.Image != null && row.Image.Length > 0)
                {
                    Image thumb = null;
                    try { thumb = ImageHelper.MakeThumbnail(row.Image, 60); }
                    catch { thumb = null; }

                    if (thumb != null)
                    {
                        dgvProducts.Rows[idx].Cells["Image"].Value = thumb;
                    }
                }
            }

            // Счётчик записей на форме
            UpdateSearchStatus(_filteredProducts.Count, _allProducts.Count);

            if (_lblPageInfo != null)
                _lblPageInfo.Text = string.Format("Стр. {0} из {1} | Показано {2} из {3}",
                    _page, _pageCount, end - start, _filteredProducts.Count);

            if (_btnPrevPage != null) _btnPrevPage.Enabled = _page > 1;
            if (_btnNextPage != null) _btnNextPage.Enabled = _page < _pageCount;
        }

        /// <summary>
        /// Показывает, сколько товаров найдено и сколько всего.
        /// </summary>
        private void UpdateSearchStatus(int shown, int total)
        {
            if (lblSearchStatus == null) return;

            if (shown == total)
                lblSearchStatus.Text = string.Format("Товаров: {0}", total);
            else
                lblSearchStatus.Text = string.Format("Найдено: {0} из {1}", shown, total);
        }

        /// <summary>
        /// Остаток 2 и меньше — строка выделяется красным (условное форматирование).
        /// </summary>
        private void dgvProducts_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0) return;

            object cellValue = dgvProducts.Rows[e.RowIndex].Cells["Stock_quantity"].Value;
            if (cellValue == null || cellValue == DBNull.Value) return;

            int stock;
            if (!int.TryParse(cellValue.ToString(), out stock)) return;

            if (stock <= 2)
            {
                dgvProducts.Rows[e.RowIndex].DefaultCellStyle.ForeColor = Color.Red;
                dgvProducts.Rows[e.RowIndex].DefaultCellStyle.BackColor = Color.FromArgb(255, 235, 235);
            }
            else
            {
                dgvProducts.Rows[e.RowIndex].DefaultCellStyle.ForeColor = Color.Black;
                dgvProducts.Rows[e.RowIndex].DefaultCellStyle.BackColor = Color.White;
            }
        }

        /// <summary>
        /// Esc очищает поле поиска и сбрасывает фильтр.
        /// </summary>
        private void txtSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                txtSearch.Clear();
                ApplyLiveFilter(string.Empty);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        // --- 3. ОБРАБОТЧИКИ КНОПОК ---

        // Поиск и фильтрация
        private void btnSearch_Click(object sender, EventArgs e)
        {
            ApplyLiveFilter(txtSearch.Text);
        }

        private void cmbSort_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_loading) return;
            ApplyLiveFilter(txtSearch.Text);
        }

        private void cmbFilter_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_loading) return;
            ApplyLiveFilter(txtSearch.Text);
        }

        // ДОБАВЛЕНИЕ
        private void btnAdd_Click(object sender, EventArgs e)
        {
            if (cmbModel.SelectedValue == null || cmbSupplier.SelectedValue == null)
            {
                MessageBox.Show("Выберите модель и поставщика!");
                return;
            }

            if (!ValidationHelper.OnlyDigits(txtPrice.Text.Trim()))
            {
                MessageBox.Show("Цена должна состоять только из цифр!");
                txtPrice.Focus();
                return;
            }

            decimal price = Convert.ToDecimal(txtPrice.Text.Trim());
            if (price <= 0)
            {
                MessageBox.Show("Введите корректную цену!");
                return;
            }

            try
            {
                using (MySqlConnection conn = new MySqlConnection(connectionString))
                {
                    conn.Open();

                    // Получаем brand_id, так как он нужен в таблице Phone
                    int brandId = 0;
                    string getBrandSql = "SELECT brand_id FROM Model WHERE idModel = @mid";
                    using (MySqlCommand cmdB = new MySqlCommand(getBrandSql, conn))
                    {
                        cmdB.Parameters.AddWithValue("@mid", cmbModel.SelectedValue);
                        object res = cmdB.ExecuteScalar();
                        if (res != null && res != DBNull.Value)
                            brandId = Convert.ToInt32(res);
                    }

                    string sql = @"INSERT INTO Phone (model_id, brand_id, price, Stock_quantity, supplier_id)
                                   VALUES (@mid, @bid, @price, @qty, @sid)";
                    using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@mid", cmbModel.SelectedValue);
                        cmd.Parameters.AddWithValue("@bid", brandId);
                        cmd.Parameters.AddWithValue("@price", price);
                        cmd.Parameters.AddWithValue("@qty", (int)numQuantity.Value);
                        cmd.Parameters.AddWithValue("@sid", cmbSupplier.SelectedValue);
                        cmd.ExecuteNonQuery();

                        // Сохраняем рисунок товара, если он был выбран
                        if (!string.IsNullOrEmpty(_pendingImagePath))
                        {
                            long newId = cmd.LastInsertedId;
                            SaveProductImage(newId, _pendingImagePath);
                            _pendingImagePath = null;
                        }
                    }
                }
                MessageBox.Show("Товар успешно добавлен!");
                ClearForm();
                LoadProducts(txtSearch.Text, cmbSort.Text, cmbFilter.Text);
            }
            catch (Exception ex) { MessageBox.Show("Ошибка добавления: " + ex.Message); }
        }

        // РЕДАКТИРОВАНИЕ
        private void btnEdit_Click(object sender, EventArgs e)
        {
            if (_selectedPhoneId == -1)
            {
                MessageBox.Show("Выберите товар из таблицы для редактирования!");
                return;
            }

            if (cmbModel.SelectedValue == null || cmbSupplier.SelectedValue == null)
            {
                MessageBox.Show("Выберите модель и поставщика!");
                return;
            }

            if (!ValidationHelper.OnlyDigits(txtPrice.Text.Trim()))
            {
                MessageBox.Show("Цена должна состоять только из цифр!");
                txtPrice.Focus();
                return;
            }

            try
            {
                using (MySqlConnection conn = new MySqlConnection(connectionString))
                {
                    conn.Open();

                    int brandId = 0;
                    string getBrandSql = "SELECT brand_id FROM Model WHERE idModel = @mid";
                    using (MySqlCommand cmdB = new MySqlCommand(getBrandSql, conn))
                    {
                        cmdB.Parameters.AddWithValue("@mid", cmbModel.SelectedValue);
                        object res = cmdB.ExecuteScalar();
                        if (res != null && res != DBNull.Value)
                            brandId = Convert.ToInt32(res);
                    }

                    string sql = @"UPDATE Phone
                                   SET model_id = @mid, brand_id = @bid, price = @price,
                                       Stock_quantity = @qty, supplier_id = @sid
                                   WHERE idPhone = @id";
                    using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@mid", cmbModel.SelectedValue);
                        cmd.Parameters.AddWithValue("@bid", brandId);
                        cmd.Parameters.AddWithValue("@price", Convert.ToDecimal(txtPrice.Text.Trim()));
                        cmd.Parameters.AddWithValue("@qty", (int)numQuantity.Value);
                        cmd.Parameters.AddWithValue("@sid", cmbSupplier.SelectedValue);
                        cmd.Parameters.AddWithValue("@id", _selectedPhoneId);
                        cmd.ExecuteNonQuery();

                        if (!string.IsNullOrEmpty(_pendingImagePath))
                        {
                            SaveProductImage(_selectedPhoneId, _pendingImagePath);
                            _pendingImagePath = null;
                        }
                    }
                }
                MessageBox.Show("Товар успешно обновлен!");
                LoadProducts(txtSearch.Text, cmbSort.Text, cmbFilter.Text);
            }
            catch (Exception ex) { MessageBox.Show("Ошибка редактирования: " + ex.Message); }
        }

        // УДАЛЕНИЕ
        private void btnDelete_Click(object sender, EventArgs e)
        {
            if (_selectedPhoneId == -1)
            {
                MessageBox.Show("Выберите товар из таблицы для удаления!");
                return;
            }

            if (MessageBox.Show("Вы уверены, что хотите удалить этот товар?", "Подтверждение",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                try
                {
                    using (MySqlConnection conn = new MySqlConnection(connectionString))
                    {
                        conn.Open();
                        string sql = "DELETE FROM Phone WHERE idPhone = @id";
                        using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                        {
                            cmd.Parameters.AddWithValue("@id", _selectedPhoneId);
                            cmd.ExecuteNonQuery();
                        }
                    }
                    MessageBox.Show("Товар удален!");
                    _selectedPhoneId = -1;
                    LoadProducts(txtSearch.Text, cmbSort.Text, cmbFilter.Text);
                }
                catch (Exception ex)
                {
                    // Ошибка, если товар уже продан (на него ссылается таблица Sale)
                    MessageBox.Show("Ошибка удаления. Возможно, этот товар уже фигурирует в продажах.\n\n" + ex.Message,
                        "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        // ДОБАВИТЬ РИСУНОК ТОВАРА
        private void button6_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "Выбор рисунка товара";
                dlg.Filter = "Изображения|*.jpg;*.jpeg;*.png;*.bmp|Все файлы|*.*";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    // Читаем картинку и приводим её к размеру не больше 5 МБ
                    string error;
                    byte[] bytes = ImageHelper.LoadCompressed(dlg.FileName, out error);
                    if (bytes == null)
                    {
                        MessageBox.Show(error, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    // Та же самая картинка второй раз вставлять нельзя
                    string hash = ImageHelper.ComputeHash(bytes);

                    // Хеш текущего товара не считаем дубликатом (иначе нельзя пересохранить)
                    string ownHash = null;
                    foreach (ProductRow pr in _allProducts)
                        if (pr.Id == _selectedPhoneId) ownHash = pr.ImageHash;

                    bool duplicate = false;
                    foreach (string h in _imageHashes)
                    {
                        if (h == hash && h != ownHash && h != _pendingImageHash)
                        {
                            duplicate = true;
                            break;
                        }
                    }

                    if (duplicate)
                    {
                        MessageBox.Show("Этот рисунок уже используется у другого товара!",
                            "Дубликат", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    // Копируем файл в папку Images рядом с программой
                    string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Images");
                    if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);

                    string fileName = Guid.NewGuid().ToString() + Path.GetExtension(dlg.FileName);
                    string dest = Path.Combine(folder, fileName);
                    File.WriteAllBytes(dest, bytes);

                    _pendingImagePath = dest;
                    _pendingImageBytes = bytes;
                    _pendingImageHash = hash;
                    if (!_imageHashes.Contains(hash)) _imageHashes.Add(hash);

                    // Показываем картинку в ComboBox и в превью
                    ImageItem item = new ImageItem();
                    item.Title = Path.GetFileName(dlg.FileName);
                    item.Bytes = bytes;
                    item.Hash = hash;
                    try { item.Thumb = ImageHelper.MakeThumbnail(bytes, 60); } catch { item.Thumb = null; }

                    _cmbImage.Items.Add(item);
                    _cmbImage.SelectedItem = item;

                    if (pictureBox1.Image != null)
                        pictureBox1.Image.Dispose();
                    pictureBox1.Image = ImageHelper.BytesToImage(bytes);
                    pictureBox1.SizeMode = PictureBoxSizeMode.Zoom;

                    MessageBox.Show("Рисунок прикреплён. Не забудьте сохранить товар.");
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка загрузки рисунка: " + ex.Message);
                }
            }
        }

        /// <summary>
        /// Отрисовка элементов ComboBox: миниатюра + подпись.
        /// </summary>
        private void cmbImage_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;

            ImageItem item = _cmbImage.Items[e.Index] as ImageItem;
            if (item == null) return;

            e.DrawBackground();

            Rectangle rect = new Rectangle(0, e.Index * _cmbImage.ItemHeight, e.Bounds.Width, _cmbImage.ItemHeight);

            if (item.Thumb != null)
            {
                int size = Math.Min(40, Math.Min(rect.Width - 4, rect.Height - 4));
                e.Graphics.DrawImage(item.Thumb,
                    new Rectangle(rect.X + 2, rect.Top + (rect.Height - size) / 2, size, size));
            }

            using (SolidBrush brush = new SolidBrush(e.ForeColor))
            {
                e.Graphics.DrawString(item.Title, _cmbImage.Font, brush,
                    new RectangleF(rect.X + 48, rect.Top, rect.Width - 50, rect.Height),
                    new StringFormat { LineAlignment = StringAlignment.Center });
            }

            e.DrawFocusRectangle();
        }

        /// <summary>
        /// Выбор рисунка в ComboBox — показываем его в превью.
        /// </summary>
        private void cmbImage_SelectedIndexChanged(object sender, EventArgs e)
        {
            ImageItem item = _cmbImage.SelectedItem as ImageItem;
            if (item == null) return;

            try
            {
                if (pictureBox1.Image != null)
                    pictureBox1.Image.Dispose();
                pictureBox1.Image = ImageHelper.BytesToImage(item.Bytes);
                pictureBox1.SizeMode = PictureBoxSizeMode.Zoom;
            }
            catch { }
        }

        /// <summary>
        /// Сохраняет путь к рисунку товара в БД (в таблицу ProductImage
        /// создаётся автоматически, если её нет).
        /// </summary>
        private void SaveProductImage(long phoneId, string imagePath)
        {
            try
            {
                using (MySqlConnection conn = new MySqlConnection(connectionString))
                {
                    conn.Open();

                    using (MySqlCommand create = new MySqlCommand(
                        "CREATE TABLE IF NOT EXISTS ProductImage (" +
                        "id INT AUTO_INCREMENT PRIMARY KEY, " +
                        "phone_id INT NOT NULL, " +
                        "file_name VARCHAR(255) NOT NULL, " +
                        "UNIQUE KEY uq_phone (phone_id))", conn))
                    {
                        create.ExecuteNonQuery();
                    }

                    using (MySqlCommand upd = new MySqlCommand(
                        "INSERT INTO ProductImage (phone_id, file_name) VALUES (@id, @f) " +
                        "ON DUPLICATE KEY UPDATE file_name = @f", conn))
                    {
                        upd.Parameters.AddWithValue("@id", phoneId);
                        upd.Parameters.AddWithValue("@f", imagePath);
                        upd.ExecuteNonQuery();
                    }

                    // Сам рисунок храним в phone.phone_image
                    if (_pendingImageBytes != null && _pendingImageBytes.Length > 0)
                    {
                        using (MySqlCommand upd2 = new MySqlCommand(
                            "UPDATE Phone SET phone_image = @img WHERE idPhone = @id", conn))
                        {
                            upd2.Parameters.AddWithValue("@img", _pendingImageBytes);
                            upd2.Parameters.AddWithValue("@id", phoneId);
                            upd2.ExecuteNonQuery();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Товар сохранён, но рисунок записать не удалось: " + ex.Message);
            }
        }

        // ВЫХОД
        private void btnExit_Click(object sender, EventArgs e)
        {
            // Возвращаемся в меню своей роли
            Ui.ReturnToMenu(this);
        }

        /// <summary>
        /// Очистка полей формы после добавления.
        /// </summary>
        private void ClearForm()
        {
            txtPrice.Clear();
            numQuantity.Value = 0;
            _selectedPhoneId = -1;
            _pendingImagePath = null;
            _pendingImageBytes = null;
            _pendingImageHash = null;
            if (_cmbImage != null) _cmbImage.Items.Clear();
            if (pictureBox1.Image != null)
            {
                pictureBox1.Image.Dispose();
                pictureBox1.Image = null;
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _searchTimer.Stop();
            _searchTimer.Dispose();
            base.OnFormClosed(e);
        }

        private void dgvProducts_SelectionChanged(object sender, EventArgs e)
        {
            if (dgvProducts.SelectedRows.Count == 0) return;

            try
            {
                DataGridViewRow row = dgvProducts.SelectedRows[0];

                if (row.Cells["idPhone"].Value != null && row.Cells["idPhone"].Value != DBNull.Value)
                    _selectedPhoneId = Convert.ToInt32(row.Cells["idPhone"].Value);

                if (row.Cells["Price"].Value != null && row.Cells["Price"].Value != DBNull.Value)
                    txtPrice.Text = row.Cells["Price"].Value.ToString();

                if (row.Cells["Stock_quantity"].Value != null && row.Cells["Stock_quantity"].Value != DBNull.Value)
                    numQuantity.Value = Convert.ToInt32(row.Cells["Stock_quantity"].Value);

                string modelName = Convert.ToString(row.Cells["Model"].Value);
                string brandName = Convert.ToString(row.Cells["Brand"].Value);
                string supplierName = Convert.ToString(row.Cells["Supplier"].Value);

                foreach (DataRowView item in cmbModel.Items)
                {
                    if (item["name"].ToString() == modelName) { cmbModel.SelectedItem = item; break; }
                }
                foreach (DataRowView item in cmbBrand.Items)
                {
                    if (item["name"].ToString() == brandName) { cmbBrand.SelectedItem = item; break; }
                }
                foreach (DataRowView item in cmbSupplier.Items)
                {
                    if (item["name"].ToString() == supplierName) { cmbSupplier.SelectedItem = item; break; }
                }

                // Показываем рисунок выбранного товара в ComboBox и в превью
                foreach (ProductRow pr in _allProducts)
                {
                    if (pr.Id != _selectedPhoneId) continue;
                    if (pr.Image == null || pr.Image.Length == 0) break;

                    ImageItem imgItem = new ImageItem();
                    imgItem.Title = pr.Brand + " " + pr.Model;
                    imgItem.Bytes = pr.Image;
                    imgItem.Hash = pr.ImageHash;
                    try { imgItem.Thumb = ImageHelper.MakeThumbnail(pr.Image, 60); } catch { imgItem.Thumb = null; }

                    _cmbImage.Items.Clear();
                    _cmbImage.Items.Add(imgItem);
                    _cmbImage.SelectedIndex = 0;
                    break;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка при выборе строки: " + ex.Message);
            }
        }
    }
}
