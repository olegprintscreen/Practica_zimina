using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text.RegularExpressions;
using System.Linq;
using System.Windows.Forms;
using System.Security.Cryptography;

namespace Practica_zimina


{
    /// <summary>
    /// Параметры подключения к базе данных MySQL.
    /// Строка подключения берётся из настроек приложения
    /// (AppSettings), поэтому её можно изменить в форме настроек.
    /// </summary>
    public static class DbConfig
    {
        public static string ConnectionString
        {
            get { return AppSettings.ConnectionString; }
        }
    }

    /// <summary>
    /// Проверки ввода данных по требованиям технического задания.
    /// </summary>
    public static class ValidationHelper
    {
        // Только русские буквы, пробел и дефис (ФИО, название организации, адрес)
        public static bool OnlyRussianAndDash(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            return Regex.IsMatch(text, @"^[А-Яа-яЁё\s\-]+$");
        }

        // Только цифры (телефон, цена, количество)
        public static bool OnlyDigits(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            return Regex.IsMatch(text, @"^\d+$");
        }

        // Логин: от 4 до 32 символов
        public static bool IsLogin(string text)
        {
            return !string.IsNullOrWhiteSpace(text) && text.Length >= 4 && text.Length <= 32;
        }

        // Пароль: от 8 до 64 символов
        public static bool IsPassword(string text)
        {
            return !string.IsNullOrWhiteSpace(text) && text.Length >= 8 && text.Length <= 64;
        }

        // Проверка на совпадение с начала поля (для «живого» поиска по модели)
        public static bool StartsWith(string value, string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;
            return (value ?? string.Empty).Trim()
                .ToLowerInvariant()
                .StartsWith(query.Trim().ToLowerInvariant(), StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Работа с изображениями товара: загрузка, сжатие до 5 МБ,
    /// хеш для запрета дублей и превью для таблицы.
    /// </summary>
    public static class ImageHelper
    {
        /// <summary>Максимальный размер изображения — 5 МБ.</summary>
        public const long MaxBytes = 5L * 1024 * 1024;

        /// <summary>
        /// Читает файл и возвращает байты изображения не больше 5 МБ.
        /// Если файл больше — изображение пережимается (JPEG) до нужного размера.
        /// </summary>
        public static byte[] LoadCompressed(string path, out string error)
        {
            error = "";
            try
            {
                byte[] raw = File.ReadAllBytes(path);

                if (raw.Length <= MaxBytes)
                {
                    // Проверяем, что это вообще картинка
                    using (var ms = new MemoryStream(raw))
                    using (Image test = Image.FromStream(ms))
                    {
                        test.Width.ToString();
                    }
                    return raw;
                }

                // Файл больше 5 МБ — пережимаем
                using (Image src = Image.FromFile(path))
                {
                    Image current = new Bitmap(src);
                    byte[] result = null;

                    for (int attempt = 0; attempt < 8; attempt++)
                    {
                        result = EncodeJpeg(current, 85);
                        if (result.Length <= MaxBytes) break;

                        // Уменьшаем размер и качество
                        int newW = Math.Max(64, current.Width / 2);
                        int newH = Math.Max(64, current.Height / 2);
                        Bitmap smaller = new Bitmap(newW, newH);
                        using (Graphics g = Graphics.FromImage(smaller))
                        {
                            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                            g.DrawImage(current, 0, 0, newW, newH);
                        }
                        current.Dispose();
                        current = smaller;
                    }

                    if (result.Length > MaxBytes)
                    {
                        error = "Не удалось сжать изображение до 5 МБ.";
                        return null;
                    }
                    return result;
                }
            }
            catch (Exception ex)
            {
                error = "Не удалось прочитать изображение: " + ex.Message;
                return null;
            }
        }

        /// <summary>Кодирует картинку в JPEG с указанным качеством.</summary>
        public static byte[] EncodeJpeg(Image image, int quality)
        {
            using (Bitmap bmp = new Bitmap(image))
            using (MemoryStream ms = new MemoryStream())
            {
                ImageCodecInfo codec = ImageCodecInfo.GetImageEncoders()
                    .FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);

                using (EncoderParameters ep = new EncoderParameters(1))
                {
                    ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)quality);
                    bmp.Save(ms, codec, ep);
                }
                return ms.ToArray();
            }
        }

        /// <summary>SHA-256 хеш картинки — по нему запрещаем дубли.</summary>
        public static string ComputeHash(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
            }
        }

        /// <summary>Превращает байты из БД в картинку.</summary>
        public static Image BytesToImage(byte[] data)
        {
            if (data == null || data.Length == 0) return null;
            using (MemoryStream ms = new MemoryStream(data))
            {
                using (Image copy = Image.FromStream(ms))
                {
                    return new Bitmap(copy);
                }
            }
        }

        /// <summary>Небольшое превью для таблицы.</summary>
        public static Image MakeThumbnail(byte[] data, int size)
        {
            Image src = BytesToImage(data);
            if (src == null) return null;

            double ratio = Math.Min((double)size / src.Width, (double)size / src.Height);
            int w = Math.Max(1, (int)(src.Width * ratio));
            int h = Math.Max(1, (int)(src.Height * ratio));

            Bitmap bmp = new Bitmap(w, h);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(src, 0, 0, w, h);
            }
            src.Dispose();
            return bmp;
        }
    }

    /// <summary>
    /// Вспомогательные функции интерфейса: создание элементов без дизайнера,
    /// подтверждение выхода и возврат в меню.
    /// </summary>
    public static class Ui
    {
        public static Label MakeLabel(string text, int x, int y)
        {
            Label l = new Label();
            l.AutoSize = true;
            l.Text = text;
            l.Location = new Point(x, y);
            return l;
        }

        public static Button MakeButton(string text, int x, int y, int width)
        {
            Button b = new Button();
            b.Text = text;
            b.Location = new Point(x, y);
            b.Size = new Size(width, 28);
            return b;
        }

        /// <summary>
        /// Выход из приложения с подтверждением.
        /// </summary>
        public static void ExitApplication(Form owner)
        {
            DialogResult r = MessageBox.Show("Вы уверены, что хотите закрыть приложение?",
                "Подтверждение", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r == DialogResult.Yes)
            {
                Application.Exit();
            }
        }

        /// <summary>
        /// Возврат в меню своей роли. Само текущее окно закрывается.
        /// </summary>
        public static void ReturnToMenu(Form child)
        {
            if (Session.MenuForm != null && !Session.MenuForm.IsDisposed)
            {
                Session.MenuForm.Show();
                Session.MenuForm.WindowState = FormWindowState.Normal;
            }
            child.Close();
        }

        /// <summary>
        /// Включает нумерацию строк в таблице (колонка заголовков слева).
        /// Работает и для таблиц с привязкой, и для ручного заполнения.
        /// offsetFunc позволяет нумеровать с учётом постраничной выдачи.
        /// </summary>
        public static void EnableRowNumbering(DataGridView dgv, Func<int, int> offsetFunc)
        {
            if (dgv == null) return;

            dgv.RowHeadersVisible = true;

            // Чтобы не подписываться дважды при повторном вызове
            DataGridViewRowPostPaintEventHandler old;
            if (_numberingHandlers.TryGetValue(dgv, out old))
                dgv.RowPostPaint -= old;

            DataGridViewRowPostPaintEventHandler handler = delegate(object s, DataGridViewRowPostPaintEventArgs e)
            {
                DataGridView g = s as DataGridView;
                if (g == null) return;
                if (e.RowIndex < 0) return;
                if (g.AllowUserToAddRows && e.RowIndex == g.Rows.Count - 1) return;

                int number = e.RowIndex + 1;
                if (offsetFunc != null) number = offsetFunc(e.RowIndex);

                Rectangle rect = g.GetCellDisplayRectangle(0, e.RowIndex, false);
                if (rect.Width <= 0 || rect.Height <= 0) return;

                using (SolidBrush brush = new SolidBrush(Color.DimGray))
                using (StringFormat fmt = new StringFormat())
                {
                    fmt.Alignment = StringAlignment.Center;
                    fmt.LineAlignment = StringAlignment.Center;
                    e.Graphics.DrawString(number.ToString(), g.Font, brush, rect, fmt);
                }
            };

            _numberingHandlers[dgv] = handler;
            dgv.RowPostPaint += handler;
        }

        private static readonly System.Collections.Generic.Dictionary<DataGridView, DataGridViewRowPostPaintEventHandler> _numberingHandlers =
            new System.Collections.Generic.Dictionary<DataGridView, DataGridViewRowPostPaintEventHandler>();

        public static void EnableRowNumbering(DataGridView dgv)
        {
            EnableRowNumbering(dgv, null);
        }

        /// <summary>
        /// Добавляет в форму индикатор обратного отсчёта до блокировки
        /// по бездействию (задание 04 УП.02).
        ///
        /// Счётчик показывается только когда пользователь ничего не делает.
        /// Пока идёт работа (мышь, клавиатура) — надпись скрыта, потому что
        /// бездействия ещё нет. Как только пользователь замирает, надпись
        /// появляется и отсчитывает время до блокировки.
        /// </summary>
        public static void AddIdleIndicator(Form form)
        {
            if (form == null) return;

            Label label = new Label();
            label.AutoSize = true;
            label.ForeColor = Color.DimGray;
            label.Visible = false;
            label.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            form.Controls.Add(label);

            ToolTip tip = new ToolTip();
            tip.SetToolTip(label, "Журнал блокировки: idle.log рядом с программой" +
                Environment.NewLine + "и в %APPDATA%\\Practica_zimina");

            System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
            timer.Interval = 500;

            timer.Tick += delegate
            {
                if (form.IsDisposed || label.IsDisposed) { timer.Stop(); return; }

                double idle = IdleManager.IdleSeconds;

                // Пока пользователь работает — счётчик не показываем.
                if (idle < 2)
                {
                    label.Visible = false;
                    return;
                }

                label.Visible = true;
                label.Text = "Бездействие " + ((int)idle).ToString() + " с — блокировка через " +
                    IdleManager.RemainingSeconds + " с (порог " + IdleManager.TimeoutSeconds + " с)";
            };

            form.Load += delegate { label.Location = new Point(8, form.ClientSize.Height - 24); };
            form.Disposed += delegate { timer.Stop(); timer.Dispose(); };
            timer.Start();
        }

        /// <summary>
        /// Закрыть окно и открыть другое (например, из меню — форму раздела).
        /// </summary>
        public static void OpenFromMenu(Form menu, Form child)
        {
            if (Session.MenuForm == null || Session.MenuForm.IsDisposed)
                Session.MenuForm = menu;

            menu.Hide();
            AddIdleIndicator(child);
            child.FormClosed += (s, e) =>
            {
                if (!Session.IsLocked && !menu.IsDisposed) menu.Show();
            };
            child.Show();
            child.BringToFront();
        }
    }
}
