using System;
using System.Windows.Forms;

namespace Practica_zimina
{
    public partial class Admin : Form
    {
        private int _userId;
        private string _fio;

        public Admin()
        {
            InitializeComponent();
            _userId = Session.UserId;
            _fio = Session.Fio;
            Ui.AddIdleIndicator(this);
            IdleManager.Start();
        }

        public Admin(int userId, string fio)
        {
            InitializeComponent();
            _userId = userId;
            _fio = fio;
            Ui.AddIdleIndicator(this);
            IdleManager.Start();
        }

        private void Admin_Load(object sender, EventArgs e)
        {
            this.Text = "Панель администратора — " + _fio;
            Session.MenuForm = this;
            Session.Role = "Администратор";
        }

        // Товары (только просмотр)
        private void button1_Click(object sender, EventArgs e)
        {
            Ui.OpenFromMenu(this, new Products());
        }

        // Поставщики (только просмотр)
        private void button2_Click(object sender, EventArgs e)
        {
            Ui.OpenFromMenu(this, new Suppliers());
        }

        // Продажи (только просмотр + смена статуса)
        private void button3_Click(object sender, EventArgs e)
        {
            Ui.OpenFromMenu(this, new Sales());
        }

        // Пользователи
        private void button4_Click(object sender, EventArgs e)
        {
            Ui.OpenFromMenu(this, new Users());
        }

        // Спец. возможности
        private void button5_Click(object sender, EventArgs e)
        {
            Ui.OpenFromMenu(this, new SpecialFeatures());
        }

        // Клиенты (только просмотр)
        private void button7_Click(object sender, EventArgs e)
        {
            Ui.OpenFromMenu(this, new Customers());
        }

        // Выход из приложения с подтверждением
        private void button6_Click(object sender, EventArgs e)
        {
            Ui.ExitApplication(this);
        }

        // Витрина товаров (задание 05)
        private void btnCatalog_Click(object sender, EventArgs e)
        {
            Ui.OpenFromMenu(this, new Catalog());
        }

        // Списание товаров (задание 06)
        private void btnWriteOff_Click(object sender, EventArgs e)
        {
            Ui.OpenFromMenu(this, new WriteOff());
        }
    }
}
