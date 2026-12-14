using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using System.IO;

namespace Practica_zimina


{
    public partial class Сaptcha : Form
    {
        private string _correctCaptcha = "";
        public bool IsSuccess { get; private set; } = false;

        // Счётчик неверных попыток и блокировка
        private int _wrongAttempts = 0;
        private const int MaxAttempts = 3;
        private const int LockSeconds = 10;
        private DateTime _lockUntil = DateTime.MinValue;
        private System.Windows.Forms.Timer _lockTimer;

        /// <summary>
        /// Готовые варианты капчи: ресурс с картинкой и правильный ответ.
        /// По условию задания используются заранее подготовленные изображения
        /// (4 символа с пересекающимися линиями и шумом).
        /// </summary>
        private static readonly string[] CaptchaResources =
        {
            "Practica_zimina.Resources.captcha1.png",
            "Practica_zimina.Resources.captcha2.png",
            "Practica_zimina.Resources.captcha3.png",
            "Practica_zimina.Resources.captcha4.png",
            "Practica_zimina.Resources.captcha5.png",
            "Practica_zimina.Resources.captcha6.png"
        };

        private static readonly string[] CaptchaAnswers =
        {
            "K7TQ", "M4XB", "9WPR", "3FZL", "H6YD", "R2CV"
        };

        private static readonly Random Rnd = new Random();

        public Сaptcha()
        {
            InitializeComponent();

            // По техническому заданию код капчи — 4 символа.
            txtCaptchaInput.MaxLength = 4;

            this.AcceptButton = btnCheck;   // Enter — подтвердить
            this.CancelButton = button2;   // Esc — выход

            // Таймер обратного отсчёта блокировки
            _lockTimer = new System.Windows.Forms.Timer();
            _lockTimer.Interval = 1000;
            _lockTimer.Tick += _lockTimer_Tick;
        }

        // Этот метод вызывается при открытии формы
        private void Captcha_Load(object sender, EventArgs e)
        {
            GenerateNewCaptcha();
            txtCaptchaInput.Focus();
        }

        /// <summary>
        /// Генерация нового кода и отрисовка картинки.
        /// </summary>
        private void GenerateNewCaptcha()
        {
            int index = Rnd.Next(CaptchaResources.Length);
            _correctCaptcha = CaptchaAnswers[index];

            Image image = LoadCaptchaImage(CaptchaResources[index]);
            if (image != null)
            {
                picCaptcha.Image = image;
                picCaptcha.SizeMode = PictureBoxSizeMode.StretchImage;
            }

            txtCaptchaInput.Clear();
            txtCaptchaInput.Focus();
        }

        /// <summary>
        /// Загружает картинку капчи из ресурсов приложения.
        /// </summary>
        private static Image LoadCaptchaImage(string resourceName)
        {
            try
            {
                Assembly assembly = Assembly.GetExecutingAssembly();
                using (Stream stream = assembly.GetManifestResourceStream(resourceName))
                {
                    if (stream == null) return null;

                    using (MemoryStream copy = new MemoryStream())
                    {
                        stream.CopyTo(copy);
                        copy.Position = 0;
                        using (Image temp = Image.FromStream(copy))
                        {
                            return new Bitmap(temp);
                        }
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        private void btnCheck_Click(object sender, EventArgs e)
        {
            string input = txtCaptchaInput.Text.Trim();

            // Проверка длины введённого кода: ровно 4 символа
            if (input.Length != 4)
            {
                MessageBox.Show("Введите 4 символа с картинки!", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtCaptchaInput.Focus();
                txtCaptchaInput.SelectAll();
                return;
            }

            if (string.Equals(input, _correctCaptcha, StringComparison.OrdinalIgnoreCase))
            {
                IsSuccess = true;
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            else
            {
                // Неверный код — блокировка ввода на 10 секунд
                _wrongAttempts++;
                GenerateNewCaptcha();

                MessageBox.Show("Капча введена неверно! Повторите ввод через 10 секунд.",
                    "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);

                StartLock();
            }
        }

        /// <summary>
        /// Блокирует ввод на 10 секунд после неверной попытки ввода капчи.
        /// </summary>
        private void StartLock()
        {
            _wrongAttempts = 0;
            _lockUntil = DateTime.Now.AddSeconds(LockSeconds);

            txtCaptchaInput.Enabled = false;
            btnCheck.Enabled = false;
            btnRefresh.Enabled = false;

            UpdateLockLabel();
            _lockTimer.Start();
        }

        private void _lockTimer_Tick(object sender, EventArgs e)
        {
            if (DateTime.Now >= _lockUntil)
            {
                _lockTimer.Stop();
                _lockUntil = DateTime.MinValue;

                txtCaptchaInput.Enabled = true;
                btnCheck.Enabled = true;
                btnRefresh.Enabled = true;

                UpdateLockLabel();
                GenerateNewCaptcha();
            }
            else
            {
                UpdateLockLabel();
            }
        }

        /// <summary>
        /// Показывает, сколько секунд осталось до конца блокировки.
        /// </summary>
        private void UpdateLockLabel()
        {
            int left = (int)Math.Ceiling((_lockUntil - DateTime.Now).TotalSeconds);
            if (left < 0) left = 0;

            if (left > 0)
            {
                this.Text = "Капча — заблокировано (" + left + " с.)";
                txtCaptchaInput.Enabled = false;
                btnCheck.Enabled = false;
                btnRefresh.Enabled = false;
            }
            else
            {
                this.Text = "Введите код";
                txtCaptchaInput.Enabled = true;
                btnCheck.Enabled = true;
                btnRefresh.Enabled = true;
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (_lockTimer != null)
            {
                _lockTimer.Stop();
                _lockTimer.Dispose();
                _lockTimer = null;
            }
            base.OnFormClosed(e);
        }

        private void btnRefresh_Click(object sender, EventArgs e)
        {
            GenerateNewCaptcha();
        }

        /// <summary>
        /// Кнопка «Выход» — закрытие приложения с подтверждением.
        /// </summary>
        private void button2_Click(object sender, EventArgs e)
        {
            DialogResult r = MessageBox.Show("Вы уверены, что хотите закрыть приложение?",
                "Подтверждение", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r == DialogResult.Yes)
            {
                IsSuccess = false;
                this.DialogResult = DialogResult.Cancel;
                Application.Exit();
            }
        }
    }
}
