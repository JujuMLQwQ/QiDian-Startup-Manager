using System;

namespace QiDian
{
    static class AdminProbe
    {
        [STAThread]
        static void Main(string[] args)
        {
            Console.WriteLine("admin=" + OsInfo.IsAdmin);
            Console.WriteLine("os=" + OsInfo.FullName);
            Console.WriteLine("taskInstalled(before)=" + SelfStart.IsTaskInstalled());
            bool c = SelfStart.CreateTask();
            Console.WriteLine("create=" + c + " installed=" + SelfStart.IsTaskInstalled());
            bool d = SelfStart.DeleteTask();
            Console.WriteLine("delete=" + d + " installed=" + SelfStart.IsTaskInstalled());
            Console.WriteLine("DONE");
        }
    }
}
