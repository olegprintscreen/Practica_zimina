using System;
using System.Windows.Forms;

namespace Practica_zimina
{
    public partial class Merchandiser : Form
    {
        private int _userId;
        private string _fio;
        public Merchandiser()
        {
            InitializeComponent();
            _userId = Session.UserId;
            _fio = Session.Fio;
            Session.Role = "Товаровед";
            Ui.AddIdleIndicator(this);
            IdleManager.Start();
        }

        public Merchandiser(int userId, string fio)
        {
            InitializeComponent();
            _userId = userId;
            _fio = fio;

            if (Session.UserId == -1)
            {
                Session.UserId = userId;
                Session.Fio = fio;
            }
            Session.Role = "Товаровед";
            Ui.AddIdleIndicator(this);
            IdleManager.Start();
        }

        private void button1_Click(object sender, EventArgs e)
        {
            Ui.OpenFromMenu(this, new Products());
        }

        private void button2_Click(object sender, EventArgs e)
        {
            Ui.OpenFromMenu(this, new Suppliers());
        }

        private void button3_Click(object sender, EventArgs e)
        {
            Ui.OpenFromMenu(this, new Sales());
        }

        private void Merchandiser_Load(object sender, EventArgs e)
        {
            this.Text = "Панель товароведа — " + _fio;
            Session.MenuForm = this;
            Session.Role = "Товаровед";
        }

        private void button5_Click(object sender, EventArgs e)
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
