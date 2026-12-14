using System;
using System.Collections.Generic;

namespace Practica_zimina
{
    /// <summary>
    /// Общая корзина приложения: наполняется на форме «Продажи»,
    /// просматривается и оформляется на форме «Корзина».
    /// </summary>
    class BasketStore
    {
        private static readonly List<BasketItem> _items = new List<BasketItem>();

        /// <summary>Товары корзины.</summary>
        public static IList<BasketItem> Items { get { return _items; } }

        /// <summary>Общая сумма корзины.</summary>
        public static decimal Total
        {
            get
            {
                decimal sum = 0;
                foreach (BasketItem item in _items) sum += item.Sum;
                return sum;
            }
        }
        /// <summary>Очистить корзину.</summary>
        public static void Clear()
        {
            _items.Clear();
        }
    }
}
