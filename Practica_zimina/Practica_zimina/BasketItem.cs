using System;

namespace Practica_zimina
{
    /// <summary>
    /// Товар в корзине. Все товары корзины оформляются одним клиентом
    /// в один заказ (в таблицы orders / order_item).
    /// </summary>
    class BasketItem
    {
        public int PhoneId;
        public string PhoneName;
        public decimal Price;
        public int Qty;
        public int CustomerId;
        public string CustomerName;

        public decimal Sum { get { return Price * Qty; } }
    }
}
