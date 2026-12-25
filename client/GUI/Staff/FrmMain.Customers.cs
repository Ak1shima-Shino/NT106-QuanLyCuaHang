using Newtonsoft.Json.Linq;
using RetailClient.Services;
using System;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RetailClient.GUI.Shared
{
    internal sealed partial class FrmMain
    {
        private RetailList _customers;
        private void ViewCustomerOrders()
        {
            if (_customers.Selected == null)
                return;
            _customerFilter.Text = (string)_customers.Selected["id"];
            _orders.Page = 1;
            _orderStatuses.SelectedIndex = 0;
            _tabs.SelectedTab = _orders.Tab;
        }
    }
}
