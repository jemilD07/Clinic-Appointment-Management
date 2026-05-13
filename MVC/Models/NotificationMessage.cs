using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace MVC.Models
{
    public class NotificationMessage
    {
        public int UserId { get; set; }
        public string Message { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateOnly Date { get; set; }
        public DateOnly Time { get; set; }
        public string Department { get; set; }
    }
}