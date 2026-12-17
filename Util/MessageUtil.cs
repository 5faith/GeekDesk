using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace GeekDesk.Util
{
    public class MessageUtil
    {

        public const int WM_COPYDATA = 0x004A;
        public static bool SendMsgByPName(string processName, string msg)
        {
            try
            {
                Process[] processArr = Process.GetProcessesByName(processName);
                if (processArr != null && processArr.Length > 0)
                {
                    foreach (Process process in processArr)
                    {
                        IntPtr windowHandle = process.MainWindowHandle;
                        // 发送消息
                        SendCopyData(windowHandle, msg);
                    }
                    return true;
                }
                else
                {
                    return false;
                }
            } catch (Exception e)
            {
                LogUtil.WriteErrorLog(e, processName + "P发送消息失败!");
                return false;
            }
        }

        public static bool SendMsgByWName(string windowName, string msg)
        {
            try
            {
                IntPtr hwnd = FindWindow(null, windowName);
                if (hwnd != IntPtr.Zero)
                {
                    // 发送消息
                    return SendCopyData(hwnd, msg);
                } else
                {
                    return false;
                }
            }
            catch (Exception e)
            {
                LogUtil.WriteErrorLog(e, windowName + "W发送消息失败!");
                return false;
            }
        }

        /// <summary>
        /// 发送 WM_COPYDATA
        /// 用带超时的 SendMessageTimeout 代替 SendMessage:
        /// 目标进程 UI 线程卡住时, SendMessage 会把当前进程一起挂死
        /// </summary>
        private static bool SendCopyData(IntPtr hwnd, string msg)
        {
            if (hwnd == IntPtr.Zero)
            {
                return false;
            }
            CopyDataStruct cds = new CopyDataStruct(IntPtr.Zero, msg);
            IntPtr result;
            IntPtr ret = SendMessageTimeout(
                hwnd,
                WM_COPYDATA,
                IntPtr.Zero,
                ref cds,
                SMTO_ABORTIFHUNG | SMTO_BLOCK,
                SEND_MSG_TIMEOUT_MS,
                out result);
            if (ret == IntPtr.Zero)
            {
                LogUtil.WriteLog("发送消息超时! hwnd=" + hwnd + ", msg=" + msg);
                return false;
            }
            return true;
        }


        public static bool CheckProcessIsRuning(string processName)
        {
            try
            {
                Process[] processArr = Process.GetProcessesByName(processName);
                return (processArr != null && processArr.Length > 0);
            }
            catch (Exception e)
            {
                LogUtil.WriteErrorLog(e, processName + "检查进程名失败!");
                return false;
            }
        }

        public static bool CheckWindowIsRuning(string windowName)
        {
            try
            {
                IntPtr hwnd = FindWindow(null, windowName);
                return (hwnd != IntPtr.Zero);
            } catch(Exception)
            {
                return false;
            }
            
        }


        [DllImport("User32.dll", EntryPoint = "FindWindow")]
        public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        //等待目标窗口处理消息的最长时间
        private const uint SEND_MSG_TIMEOUT_MS = 1000;
        private const uint SMTO_BLOCK = 0x0001;
        private const uint SMTO_ABORTIFHUNG = 0x0002;

        [DllImport("User32.dll", EntryPoint = "SendMessageTimeout", SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(
                        IntPtr hWnd,                //目标窗体句柄
                        int Msg,                   //WM_COPYDATA
                        IntPtr wParam,             //自定义数值
                        ref CopyDataStruct lParam, //传递消息的结构体，
                        uint fuFlags,              //发送选项
                        uint uTimeout,             //超时时间(毫秒)
                        out IntPtr lpdwResult);    //处理结果

        [StructLayout(LayoutKind.Sequential)]
        public struct CopyDataStruct
        {
            public CopyDataStruct(IntPtr custom, string msg)
            {
                this.custom = custom;
                this.msg = msg;
                this.msgLength = msg.Length + 1;
            }
            public IntPtr custom;//用户定义数据  
            public int msgLength;//字符串长度
            [MarshalAs(UnmanagedType.LPStr)]
            public string msg;//字符串
        }


        [DllImport("user32")]
        public static extern bool ChangeWindowMessageFilter(uint msg, int flags);

    }
}
