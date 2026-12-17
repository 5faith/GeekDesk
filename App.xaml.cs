using GeekDesk.Constant;
using GeekDesk.MyThread;
using GeekDesk.Util;
using GeekDesk.ViewModel;
using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace GeekDesk
{
    /// <summary>
    /// App.xaml 的交互逻辑
    /// </summary>
    public partial class App : Application
    {

        System.Threading.Mutex mutex;

        //防止解锁事件重复触发重启
        private static int sessionRestarting = 0;

        public App()
        {
            this.Startup += new StartupEventHandler(App_Startup);
            this.Exit += App_Exit;
            Application.Current.DispatcherUnhandledException += Current_DispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.SessionSwitch += OnSessionSwitch;
        }


        private void App_Startup(object sender, StartupEventArgs e)
        {
            //RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly; //禁用硬件加速
            mutex = new System.Threading.Mutex(true, Constants.MY_NAME, out bool ret);
            if (!ret)
            {
                System.Threading.Thread.Sleep(2000);
                mutex = new System.Threading.Mutex(true, Constants.MY_NAME, out ret);
                if (!ret)
                {
                    MessageUtil.SendMsgByWName(
                        "GeekDesk_Main_" + Constants.MY_UUID,
                        "ShowApp"
                        );
                    Environment.Exit(0);
                }
            }
        }


    //电源监听
    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            switch (e.Mode)
            {
                case PowerModes.Resume:
                    // 系统从休眠状态唤醒
                    LogUtil.WriteLog("System resumed from sleep.");
                    ProcessUtil.ReStartApp();
                    break;
                case PowerModes.Suspend:
                    // 系统进入休眠状态
                    LogUtil.WriteLog("System is going to sleep.");
                    break;
            }
        }

        /// <summary>
        /// 会话监听: 锁屏再解锁后 WPF 的分层窗口会丢掉 GPU 纹理,
        /// 图标位图不会重新上传, 表现为图标全部空白, 只有重建窗口才能恢复.
        /// 这里和休眠唤醒保持一致, 解锁后直接重启进程
        /// </summary>
        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason != SessionSwitchReason.SessionUnlock)
            {
                return;
            }
            if (System.Threading.Interlocked.Exchange(ref sessionRestarting, 1) == 1)
            {
                return;
            }
            LogUtil.WriteLog("Session unlocked, restart app to restore icons.");

            new System.Threading.Thread(() =>
            {
                //等桌面切换完成再重启
                System.Threading.Thread.Sleep(1500);
                try
                {
                    Application app = Application.Current;
                    if (app == null)
                    {
                        return;
                    }
                    app.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        try
                        {
                            ProcessUtil.ReStartApp();
                        }
                        catch (Exception ex)
                        {
                            LogUtil.WriteErrorLog(ex, "解锁后重启程序失败");
                            System.Threading.Interlocked.Exchange(ref sessionRestarting, 0);
                        }
                    }));
                }
                catch (Exception ex)
                {
                    LogUtil.WriteErrorLog(ex, "解锁后重启程序失败");
                    System.Threading.Interlocked.Exchange(ref sessionRestarting, 0);
                }
            })
            { IsBackground = true }.Start();
        }

        /// <summary>
        /// 退出前把延时保存的数据写掉
        /// </summary>
        private void App_Exit(object sender, ExitEventArgs e)
        {
            CommonCode.FlushAppData();
        }
        

        void Current_DispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
        {
            e.Handled = true;//使用这一行代码告诉运行时，该异常被处理了，不再作为UnhandledException抛出了。
            Mouse.OverrideCursor = null;
            LogUtil.WriteErrorLog(e, "未捕获异常!");
            if (Constants.DEV)
            {
                MessageBox.Show("GeekDesk遇到一个问题, 不用担心, 这不影响其它操作!");
            }
        }

        void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            LogUtil.WriteErrorLog(e, "严重异常!");
            //MessageBox.Show("GeekDesk遇到未知问题崩溃!");
        }
        public static void DoEvents()
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,
                new DispatcherOperationCallback(
                    delegate (object f)
                    {
                        ((DispatcherFrame)f).Continue = false;
                        return null;
                    }), frame);
            Dispatcher.PushFrame(frame);
        }


    }

}
