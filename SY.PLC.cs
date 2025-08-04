using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SY.Library
{
    public class Delta_ModbusASCII
    {
        private bool mClose = false;

        public SerialPort SerialPort1;

        private object SerialLock = new object();

        private bool mPrint = false;

        public bool mState;

        private int mTime = 100;

        public bool Close
        {
            get
            {
                return mClose;
            }
            set
            {
                mClose = value;
            }
        }

        public bool Print
        {
            get
            {
                return mPrint;
            }
            set
            {
                mPrint = value;
            }
        }

        public bool State
        {
            get
            {
                return mState;
            }
            set
            {
                if (mState != value)
                {
                    mState = value;
                    if (this.StateChanged != null)
                    {
                        this.StateChanged(this, null);
                    }
                }
            }
        }

        public event EventHandler StateChanged;

        public event EventHandler<string> Receive;

        public void OnReceive(string str)
        {
            if (this.Receive != null)
            {
                this.Receive(null, str);
            }
        }

        public Delta_ModbusASCII(string PortName, int BaudRate, Parity Parity, int DataBits, StopBits StopBits)
        {
            SerialPort1 = new SerialPort();
            SerialPort1.PortName = PortName;
            SerialPort1.BaudRate = BaudRate;
            SerialPort1.Parity = Parity;
            SerialPort1.DataBits = DataBits;
            SerialPort1.StopBits = StopBits;
            SerialPort1.ReadTimeout = 1000;
            SerialPort1.WriteTimeout = 1000;
        }

        public void Connect()
        {
            try
            {
                if (SerialPort1.PortName != "" && !SerialPort1.IsOpen)
                {
                    SerialPort1.Open();
                    State = true;
                }
            }
            catch (Exception ex)
            {
                Debug.Print(ex.Message);
            }
        }

        public bool ReConnect()
        {
            while (SerialPort1.PortName != "" && !SerialPort1.IsOpen && !mClose)
            {
                try
                {
                    SerialPort1.Open();
                    State = true;
                }
                catch (Exception ex)
                {
                    Thread.Sleep(mTime);
                    Debug.Print("ReConnect:" + ex.Message + mTime);
                    mTime = ((mTime < 1000) ? (mTime + 50) : 1000);
                }
            }

            return true;
        }

        public void Closed()
        {
            try
            {
                mClose = true;
                if (SerialPort1.IsOpen)
                {
                    SerialPort1.Close();
                }
            }
            catch
            {
            }
        }

        public string PLCInversion(int mData)
        {
            return Convert.ToInt32(((mData & 0xFFFF) << 16) + ((mData & 0xFFFF0000u) >> 16)).ToString("X8");
        }

        public bool PLCWriteBit(string mDevIndex, string mDevAdd, string mByteIndex, string mDevData)
        {
            if (!SerialPort1.IsOpen)
            {
                ReConnect();
            }

            if (mDevAdd == "")
            {
                return false;
            }

            if (mDevData == "")
            {
                return false;
            }

            string text = mDevAdd.Substring(0, 1);
            string value = mDevAdd.Replace(text, "");
            string text2;
            switch (text)
            {
                case "M":
                    {
                        text2 = "0F";
                        int num = Convert.ToInt32(value);
                        value = ((num <= 1535) ? (num + 2048) : (num + 43520)).ToString("X4");
                        break;
                    }
                case "X":
                    {
                        text2 = "0F";
                        int num = Convert.ToInt32(value, 8);
                        value = (num + 1024).ToString("X4");
                        break;
                    }
                case "Y":
                    {
                        text2 = "0F";
                        int num = Convert.ToInt32(value, 8);
                        value = (num + 1280).ToString("X4");
                        break;
                    }
                case "S":
                    text2 = "0F";
                    value = Convert.ToInt32(value).ToString("X4");
                    break;
                default:
                    return false;
            }

            string str = mDevIndex + text2 + value + mByteIndex + (mDevData.Length / 2).ToString("X2") + mDevData;
            str = ":" + LRC(str) + Environment.NewLine;
            if (mPrint)
            {
                Debug.Print("PLCWriteBit:" + str);
            }

            string text3 = "";
            lock (SerialLock)
            {
                SerialPort1.Write(str);
                try
                {
                    text3 = SerialPort1.ReadLine();
                    OnReceive(text3);
                }
                catch (Exception ex)
                {
                    Debug.Print(ex.Message);
                    return false;
                }
            }

            if (mPrint)
            {
                Debug.Print("WWB:" + text3);
            }

            if (str.Contains(text3.Remove(13)))
            {
                return true;
            }

            Debug.Print("写入失败！");
            return false;
        }

        public bool PLCWriteStr(string mDevIndex, string mDevAdd, string mDevData)
        {
            if (!SerialPort1.IsOpen)
            {
                ReConnect();
            }

            if (mDevAdd == "")
            {
                return false;
            }

            if (mDevData == "")
            {
                return false;
            }

            string oldValue = mDevAdd.Substring(0, 1);
            string value = mDevAdd.Replace(oldValue, "");
            string text = "10";
            int num = Convert.ToInt32(value);
            value = ((num <= 4095) ? (num + 4096) : (num + 32768)).ToString("X4");
            num = mDevData.Length;
            string text2 = (num / 4).ToString("X4") + (num / 2).ToString("X2");
            string str = mDevIndex + text + value + text2 + mDevData;
            str = ":" + LRC(str) + Environment.NewLine;
            if (mPrint)
            {
                Debug.Print("PLCWriteStr:" + str);
            }

            string text3 = "";
            lock (SerialLock)
            {
                SerialPort1.Write(str);
                try
                {
                    text3 = SerialPort1.ReadLine();
                    OnReceive(text3);
                }
                catch (Exception ex)
                {
                    Debug.Print("PLCWriteStr:" + ex.Message);
                    return false;
                }
            }

            if (mPrint)
            {
                Debug.Print("WWS:" + text3);
            }

            if (str.Contains(text3.Remove(13)))
            {
                return true;
            }

            Debug.Print("写入失败！");
            return false;
        }

        public async void PLCWriteAsync(string mDevIndex, string mDevAdd, string mDevData)
        {
            Task taskFunc = Task.Run(delegate
            {
                try
                {
                    PLCWrite(mDevIndex, mDevAdd, mDevData);
                    State = true;
                }
                catch
                {
                    State = false;
                }
            });
            await taskFunc;
        }

        public bool PLCWrite(string mDevIndex, string mDevAdd, string mDevData)
        {
            if (!SerialPort1.IsOpen)
            {
                ReConnect();
            }

            if (mDevAdd == "")
            {
                return false;
            }

            if (mDevData == "")
            {
                return false;
            }

            string text = mDevAdd.Substring(0, 1);
            string value = mDevAdd.Replace(text, "");
            string text2;
            int num;
            switch (text)
            {
                case "M":
                    text2 = "05";
                    num = Convert.ToInt32(value);
                    value = ((num <= 1535) ? (num + 2048) : (num + 43520)).ToString("X4");
                    break;
                case "X":
                    text2 = "05";
                    num = Convert.ToInt32(value, 8);
                    value = (num + 1024).ToString("X4");
                    break;
                case "Y":
                    text2 = "05";
                    num = Convert.ToInt32(value, 8);
                    value = (num + 1280).ToString("X4");
                    break;
                case "S":
                    text2 = "05";
                    value = Convert.ToInt32(value).ToString("X4");
                    break;
                case "D":
                    text2 = "10";
                    num = Convert.ToInt32(value);
                    value = ((num <= 4095) ? (num + 4096) : (num + 32768)).ToString("X4");
                    break;
                case "W":
                    text2 = "06";
                    num = Convert.ToInt32(value);
                    value = ((num <= 4095) ? (num + 4096) : (num + 32768)).ToString("X4");
                    break;
                default:
                    return false;
            }

            num = Convert.ToInt32(mDevData, 16);
            string str;
            if (text == "D")
            {
                string text3 = num.ToString("X8");
                string value2 = text3.Substring(0, 4);
                text3 = text3.Insert(8, value2);
                text3 = text3.Remove(0, 4);
                str = mDevIndex + text2 + value + "000204" + text3;
            }
            else
            {
                string text3 = num.ToString("X4");
                str = mDevIndex + text2 + value + text3;
            }

            str = ":" + LRC(str) + Environment.NewLine;
            if (mPrint)
            {
                Debug.Print("PLCWrite:" + str);
            }

            string text4 = "";
            lock (SerialLock)
            {
                SerialPort1.ReadExisting();
                SerialPort1.Write(str);
                text4 = SerialPort1.ReadLine();
                OnReceive(text4);
            }

            if (mPrint)
            {
                Debug.Print("WW:" + text4);
            }

            if (text4 == "")
            {
                Debug.Print("写入失败！");
                return false;
            }

            if (str.Contains(text4.Remove(13)))
            {
                return true;
            }

            Debug.Print("写入失败！");
            return false;
        }

        public string PLCRead(string mDevIndex, string mDevAdd, string mByteToRead = "0001", bool mHex = false)
        {
            if (!SerialPort1.IsOpen)
            {
                ReConnect();
            }

            if (mDevAdd == null)
            {
                return "";
            }

            if (mDevAdd.Length < 2)
            {
                return "";
            }

            string text = mDevAdd.Substring(0, 1);
            string value = mDevAdd.Replace(text, "");
            string text2;
            switch (text)
            {
                case "M":
                    {
                        text2 = "01";
                        int num = Convert.ToInt32(value);
                        value = ((num <= 1535) ? (num + 2048) : (num + 43520)).ToString("X4");
                        break;
                    }
                case "X":
                    {
                        text2 = "02";
                        int num = Convert.ToInt32(value, 8);
                        value = (num + 1024).ToString("X4");
                        break;
                    }
                case "Y":
                    {
                        text2 = "01";
                        int num = Convert.ToInt32(value, 8);
                        value = (num + 1280).ToString("X4");
                        break;
                    }
                case "S":
                    text2 = "01";
                    value = Convert.ToInt32(value).ToString("X4");
                    break;
                case "D":
                    {
                        text2 = "03";
                        int num = Convert.ToInt32(value);
                        value = ((num <= 4095) ? (num + 4096) : (num + 32768)).ToString("X4");
                        mByteToRead = (Convert.ToInt32(mByteToRead, 16) * 2).ToString("X4");
                        break;
                    }
                case "W":
                    {
                        text2 = "03";
                        int num = Convert.ToInt32(value);
                        value = ((num <= 4095) ? (num + 4096) : (num + 32768)).ToString("X4");
                        break;
                    }
                default:
                    return "";
            }

            string str = mDevIndex + text2 + value + mByteToRead;
            str = ":" + LRC(str) + Environment.NewLine;
            if (mPrint)
            {
                Debug.Print("PLCRead:" + str);
            }

            string text3 = "";
            lock (SerialLock)
            {
                SerialPort1.ReadExisting();
                SerialPort1.Write(str);
                text3 = SerialPort1.ReadLine();
                OnReceive(text3);
            }

            if (mPrint)
            {
                Debug.Print("RR:" + text3);
            }

            text3 = text3.Substring(1);
            if (text3.Contains(mDevIndex + text2))
            {
                int num = 2 * Convert.ToInt32(text3.Substring(4, 2), 16);
                string text4 = text3.Substring(6, num);
                if (text == "D")
                {
                    for (int i = 1; i < num / 8 + 1; i++)
                    {
                        string value2 = text4.Substring((i - 1) * 8, 4);
                        text4 = text4.Insert(8 * i, value2);
                        text4 = text4.Remove((i - 1) * 8, 4);
                    }
                }

                if (mHex)
                {
                    text4 = "0x" + text4;
                }

                if (mPrint)
                {
                    Debug.Print("Data:" + text4);
                }

                return text4;
            }

            Debug.Print("ReadBad");
            return "";
        }

        public string ReadTemperature(string mDevIndex)
        {
            if (!SerialPort1.IsOpen)
            {
                ReConnect();
            }

            string str = mDevIndex + "0310000001";
            str = ":" + LRC(str) + Environment.NewLine;
            if (mPrint)
            {
                Debug.Print("PLCRead:" + str);
            }

            string text = "";
            lock (SerialLock)
            {
                SerialPort1.ReadExisting();
                SerialPort1.Write(str);
                text = SerialPort1.ReadLine();
                OnReceive(text);
            }

            if (mPrint)
            {
                Debug.Print("RR:" + text);
            }

            text = text.Substring(1);
            if (text.Contains(mDevIndex + "03"))
            {
                int length = 2 * Convert.ToInt32(text.Substring(4, 2), 16);
                string text2 = text.Substring(6, length);
                if (mPrint)
                {
                    Debug.Print("Data:" + text2);
                }

                return ((double)Convert.ToInt32(text2, 16) / 10.0).ToString("F1");
            }

            Debug.Print("ReadBad");
            return "";
        }

        public string ReadSV(string mDevIndex)
        {
            if (!SerialPort1.IsOpen)
            {
                ReConnect();
            }

            string str = mDevIndex + "0310010001";
            str = ":" + LRC(str) + Environment.NewLine;
            if (mPrint)
            {
                Debug.Print("PLCRead:" + str);
            }

            string text = "";
            lock (SerialLock)
            {
                SerialPort1.ReadExisting();
                SerialPort1.Write(str);
                text = SerialPort1.ReadLine();
                OnReceive(text);
            }

            if (mPrint)
            {
                Debug.Print("RR:" + text);
            }

            text = text.Substring(1);
            if (text.Contains(mDevIndex + "03"))
            {
                int length = 2 * Convert.ToInt32(text.Substring(4, 2), 16);
                string text2 = text.Substring(6, length);
                if (mPrint)
                {
                    Debug.Print("Data:" + text2);
                }

                return ((double)Convert.ToInt32(text2, 16) / 10.0).ToString("F1");
            }

            Debug.Print("ReadBad");
            return "";
        }

        public bool WriteSV(string mDevIndex, string mDevData)
        {
            if (!SerialPort1.IsOpen)
            {
                ReConnect();
            }

            if (mDevData == "")
            {
                return false;
            }

            int num = (int)(Convert.ToDouble(mDevData) * 10.0);
            if (num > 600)
            {
                num = 600;
            }

            string text = num.ToString("X4");
            string str = mDevIndex + "061001" + text;
            str = ":" + LRC(str) + Environment.NewLine;
            if (mPrint)
            {
                Debug.Print("PLCWrite:" + str);
            }

            string text2 = "";
            lock (SerialLock)
            {
                SerialPort1.ReadExisting();
                SerialPort1.Write(str);
                try
                {
                    text2 = SerialPort1.ReadLine();
                    OnReceive(text2);
                }
                catch (Exception ex)
                {
                    Debug.Print(ex.Message);
                    return false;
                }
            }

            if (mPrint)
            {
                Debug.Print("WW:" + text2);
            }

            if (str.Contains(text2.Remove(13)))
            {
                return true;
            }

            Debug.Print("写入失败！");
            return false;
        }

        public float ToFloat(string str)
        {
            try
            {
                byte[] array = new byte[4];
                array[3] = Convert.ToByte(str.Substring(0, 2), 16);
                array[2] = Convert.ToByte(str.Substring(2, 2), 16);
                array[1] = Convert.ToByte(str.Substring(4, 2), 16);
                array[0] = Convert.ToByte(str.Substring(6, 2), 16);
                return BitConverter.ToSingle(array, 0);
            }
            catch
            {
            }

            return 0f;
        }

        private string LRC(string str)
        {
            int length = str.Length;
            long num = 0L;
            int num2;
            for (num2 = 0; num2 < length; num2++)
            {
                string value = str.Substring(num2, 2);
                num += Convert.ToInt32(value, 16);
                num2++;
            }

            num &= 0xFF;
            if (num == 0)
            {
                return str + "00";
            }

            string text = (255 - num + 1).ToString("X2");
            return str + text;
        }
    }

    public class Xinjie_ModbushRTU
    {
        private bool mClose = false;

        public SerialPort SerialPort1;

        private object SerialLock = new object();

        private bool mPrint = false;

        public bool mState;

        private bool mStartReConnect = false;

        private int mTime = 100;

        public bool Close
        {
            get
            {
                return mClose;
            }
            set
            {
                mClose = value;
            }
        }

        public bool Print
        {
            get
            {
                return mPrint;
            }
            set
            {
                mPrint = value;
            }
        }

        public bool State
        {
            get
            {
                return mState;
            }
            set
            {
                if (mState != value)
                {
                    mState = value;
                    if (this.StateChanged != null)
                    {
                        this.StateChanged(this, mState);
                    }
                }
            }
        }

        public event EventHandler<bool> StateChanged;

        public event EventHandler<string> Receive;

        public void OnReceive(string str)
        {
            if (this.Receive != null)
            {
                this.Receive(null, str);
            }
        }

        public Xinjie_ModbushRTU(string PortName, int BaudRate = 19200, Parity Parity = Parity.Even, int DataBits = 8, StopBits StopBits = StopBits.One)
        {
            SerialPort1 = new SerialPort();
            SerialPort1.PortName = PortName;
            SerialPort1.BaudRate = BaudRate;
            SerialPort1.Parity = Parity;
            SerialPort1.DataBits = DataBits;
            SerialPort1.StopBits = StopBits;
        }

        public void UpdateSerial(string PortName, int BaudRate, Parity Parity, int DataBits, StopBits StopBits)
        {
            try
            {
                if (SerialPort1.IsOpen)
                {
                    SerialPort1.Close();
                }

                SerialPort1 = new SerialPort();
                SerialPort1.PortName = PortName;
                SerialPort1.BaudRate = BaudRate;
                SerialPort1.Parity = Parity;
                SerialPort1.DataBits = DataBits;
                SerialPort1.StopBits = StopBits;
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
            }
        }

        public void Connect()
        {
            try
            {
                if (SerialPort1.PortName != "" && !SerialPort1.IsOpen)
                {
                    SerialPort1.Open();
                }
            }
            catch (Exception ex)
            {
                State = false;
                Debug.Print(ex.Message);
            }
        }

        public async void StartReConnect()
        {
            if (mStartReConnect)
            {
                return;
            }

            mStartReConnect = true;
            while (mStartReConnect)
            {
                Task taskFunc = Task.Run(delegate
                {
                    try
                    {
                        SerialPort1.Open();
                        mStartReConnect = false;
                    }
                    catch (Exception ex)
                    {
                        State = false;
                        Thread.Sleep(mTime);
                        Debug.Print("ReConnect:" + ex.Message + mTime);
                        mTime = ((mTime < 1000) ? (mTime + 50) : 1000);
                    }
                });
                await taskFunc;
            }
        }

        public bool ReConnect()
        {
            while (SerialPort1.PortName != "" && !SerialPort1.IsOpen && !mClose)
            {
                try
                {
                    SerialPort1.Open();
                }
                catch (Exception ex)
                {
                    State = false;
                    Thread.Sleep(mTime);
                    Debug.Print("ReConnect:" + ex.Message + mTime);
                    mTime = ((mTime < 1000) ? (mTime + 50) : 1000);
                }
            }

            return true;
        }

        public void Closed()
        {
            try
            {
                mClose = true;
                if (SerialPort1.IsOpen)
                {
                    SerialPort1.Close();
                }
            }
            catch
            {
            }
        }

        public string PLCInversion(int mData)
        {
            return Convert.ToInt32(((mData & 0xFFFF) << 16) + ((mData & 0xFFFF0000u) >> 16)).ToString("X8");
        }

        public async void PLCWriteBitAsync(string mDevIndex, string mDevAdd, string mByteIndex, string mDevData)
        {
            Func<Task> taskFunc = () => Task.Run(delegate
            {
                try
                {
                    PLCWriteBit(mDevIndex, mDevAdd, mByteIndex, mDevData);
                }
                catch (Exception ex)
                {
                    Trace.Write(ex.Message, "WritePLCAsync");
                }
            });
            await taskFunc();
        }

        public bool PLCWriteBit(string mDevIndex, string mDevAdd, string mByteIndex, string mDevData)
        {
            if (!SerialPort1.IsOpen)
            {
                ReConnect();
            }

            if (mDevAdd == "")
            {
                return false;
            }

            if (mDevData == "")
            {
                return false;
            }

            string text = mDevAdd.Substring(0, 1);
            string value = mDevAdd.Replace(text, "");
            string text2;
            switch (text)
            {
                case "M":
                    text2 = "0F";
                    value = Convert.ToInt32(value).ToString("X4");
                    break;
                case "X":
                    {
                        text2 = "0F";
                        int num = Convert.ToInt32(value, 8);
                        value = (num + 16384).ToString("X4");
                        break;
                    }
                case "Y":
                    {
                        text2 = "0F";
                        int num = Convert.ToInt32(value, 8);
                        value = (num + 18432).ToString("X4");
                        break;
                    }
                case "S":
                    {
                        text2 = "0F";
                        int num = Convert.ToInt32(value);
                        value = (num + 20480).ToString("X4");
                        break;
                    }
                default:
                    return false;
            }

            string text3 = mDevIndex + text2 + value + mByteIndex + (mDevData.Length / 2).ToString("X2") + mDevData;
            byte[] array = StrToByte(text3);
            if (mPrint)
            {
                Console.WriteLine("PLCWriteBit:" + text3);
            }

            string text4 = "";
            int num2 = 8;
            byte[] array2 = new byte[num2];
            lock (SerialLock)
            {
                SerialPort1.ReadExisting();
                SerialPort1.Write(array, 0, array.Length);
                int bytesToRead = SerialPort1.BytesToRead;
                int num3 = 0;
                while (bytesToRead < num2)
                {
                    bytesToRead = SerialPort1.BytesToRead;
                    Thread.Sleep(1);
                    num3++;
                    if (num3 > 1000)
                    {
                        SerialPort1.ReadExisting();
                        Debug.Print("PLCWriteBit:PLC没有回应！");
                        return false;
                    }
                }

                SerialPort1.Read(array2, 0, num2);
            }

            for (int i = 0; i < num2; i++)
            {
                text4 += array2[i].ToString("X2");
            }

            if (mPrint)
            {
                Console.WriteLine("WWB:" + text4);
            }

            OnReceive(text4);
            if (text3.Contains(text4.Remove(12)))
            {
                return true;
            }

            Debug.Print("写入失败！");
            return false;
        }

        public async void PLCWriteStrAsync(string mDevIndex, string mDevAdd, string mDevData)
        {
            Func<Task> taskFunc = () => Task.Run(delegate
            {
                try
                {
                    PLCWriteStr(mDevIndex, mDevAdd, mDevData);
                }
                catch (Exception ex)
                {
                    Trace.Write(ex.Message, "WritePLCAsync");
                }
            });
            await taskFunc();
        }

        public bool PLCWriteStr(string mDevIndex, string mDevAdd, string mDevData)
        {
            if (!SerialPort1.IsOpen)
            {
                ReConnect();
            }

            if (mDevAdd == "")
            {
                return false;
            }

            if (mDevData == "")
            {
                return false;
            }

            string oldValue = mDevAdd.Substring(0, 1);
            string value = mDevAdd.Replace(oldValue, "");
            string text = "10";
            value = Convert.ToInt32(value).ToString("X4");
            int length = mDevData.Length;
            string text2 = (length / 4).ToString("X4") + (length / 2).ToString("X2");
            string text3 = mDevIndex + text + value + text2 + mDevData;
            byte[] array = StrToByte(text3);
            if (mPrint)
            {
                Console.WriteLine("PLCWriteStr:" + text3);
            }

            string text4 = "";
            int num = 8;
            byte[] array2 = new byte[num];
            lock (SerialLock)
            {
                SerialPort1.ReadExisting();
                SerialPort1.Write(array, 0, array.Length);
                int bytesToRead = SerialPort1.BytesToRead;
                int num2 = 0;
                while (bytesToRead < num)
                {
                    bytesToRead = SerialPort1.BytesToRead;
                    Thread.Sleep(1);
                    num2++;
                    if (num2 > 1000)
                    {
                        SerialPort1.ReadExisting();
                        Debug.Print("PLCWriteStr:PLC没有回应！");
                        return false;
                    }
                }

                SerialPort1.Read(array2, 0, num);
            }

            for (int i = 0; i < num; i++)
            {
                text4 += array2[i].ToString("X2");
            }

            if (mPrint)
            {
                Console.WriteLine("WWS:" + text4);
            }

            OnReceive(text4);
            if (text3.Contains(text4.Remove(12)))
            {
                return true;
            }

            Debug.Print("写入失败！");
            return false;
        }

        public async void PLCWriteAsync(string mDevIndex, string mDevAdd, string mDevData)
        {
            Func<Task> taskFunc = () => Task.Run(delegate
            {
                try
                {
                    PLCWrite(mDevIndex, mDevAdd, mDevData);
                }
                catch (Exception ex)
                {
                    Trace.Write(ex.Message, "WritePLCAsync");
                }
            });
            await taskFunc();
        }

        public bool PLCWrite(string mDevIndex, string mDevAdd, string mDevData)
        {
            if (!SerialPort1.IsOpen)
            {
                ReConnect();
            }

            if (mDevAdd == "")
            {
                return false;
            }

            if (mDevData == "")
            {
                return false;
            }

            string text = mDevAdd.Substring(0, 1);
            string value = mDevAdd.Replace(text, "");
            string text2;
            int num;
            switch (text)
            {
                case "M":
                    text2 = "05";
                    value = Convert.ToInt32(value).ToString("X4");
                    break;
                case "X":
                    text2 = "05";
                    num = Convert.ToInt32(value, 8);
                    value = (num + 16384).ToString("X4");
                    break;
                case "Y":
                    text2 = "05";
                    num = Convert.ToInt32(value, 8);
                    value = (num + 18432).ToString("X4");
                    break;
                case "S":
                    text2 = "05";
                    num = Convert.ToInt32(value);
                    value = (num + 20480).ToString("X4");
                    break;
                case "D":
                    text2 = "10";
                    value = Convert.ToInt32(value).ToString("X4");
                    break;
                case "W":
                    text2 = "06";
                    value = Convert.ToInt32(value).ToString("X4");
                    break;
                default:
                    return false;
            }

            num = Convert.ToInt32(mDevData, 16);
            string text4;
            if (text == "D")
            {
                string text3 = num.ToString("X8");
                string value2 = text3.Substring(0, 4);
                text3 = text3.Insert(8, value2);
                text3 = text3.Remove(0, 4);
                text4 = mDevIndex + text2 + value + "000204" + text3;
            }
            else
            {
                string text3 = num.ToString("X4");
                text4 = mDevIndex + text2 + value + text3;
            }

            byte[] array = StrToByte(text4);
            if (mPrint)
            {
                Console.WriteLine("PLCWrite:" + text4);
            }

            string text5 = "";
            int num2 = 8;
            byte[] array2 = new byte[num2];
            lock (SerialLock)
            {
                SerialPort1.ReadExisting();
                SerialPort1.Write(array, 0, array.Length);
                int bytesToRead = SerialPort1.BytesToRead;
                int num3 = 0;
                while (bytesToRead < num2)
                {
                    bytesToRead = SerialPort1.BytesToRead;
                    Thread.Sleep(1);
                    num3++;
                    if (num3 > 1000)
                    {
                        SerialPort1.ReadExisting();
                        Debug.Print("PLCWriteStr:PLC没有回应！");
                        return false;
                    }
                }

                SerialPort1.Read(array2, 0, num2);
            }

            for (int i = 0; i < num2; i++)
            {
                text5 += array2[i].ToString("X2");
            }

            if (mPrint)
            {
                Console.WriteLine("WW:" + text5);
            }

            OnReceive(text5);
            if (text4.Contains(text5.Remove(12)))
            {
                return true;
            }

            Debug.Print("写入失败！");
            return false;
        }

        public string PLCRead(string mDevIndex, string mDevAdd, string mByteToRead = "0001", bool mHex = false)
        {
            if (!SerialPort1.IsOpen)
            {
                StartReConnect();
                return "";
            }

            if (mDevAdd == null)
            {
                return "";
            }

            if (mDevAdd.Length < 2)
            {
                return "";
            }

            string text = mDevAdd.Substring(0, 1);
            string value = mDevAdd.Replace(text, "");
            string text2;
            switch (text)
            {
                case "M":
                    text2 = "01";
                    value = Convert.ToInt32(value).ToString("X4");
                    break;
                case "X":
                    {
                        text2 = "01";
                        int num = Convert.ToInt32(value, 8);
                        value = (num + 16384).ToString("X4");
                        break;
                    }
                case "Y":
                    {
                        text2 = "01";
                        int num = Convert.ToInt32(value, 8);
                        value = (num + 18432).ToString("X4");
                        break;
                    }
                case "S":
                    {
                        text2 = "01";
                        int num = Convert.ToInt32(value);
                        value = (num + 20480).ToString("X4");
                        break;
                    }
                case "D":
                    text2 = "03";
                    value = Convert.ToInt32(value).ToString("X4");
                    mByteToRead = (Convert.ToInt32(mByteToRead, 16) * 2).ToString("X4");
                    break;
                case "W":
                    text2 = "03";
                    value = Convert.ToInt32(value).ToString("X4");
                    break;
                default:
                    return "";
            }

            string text3 = mDevIndex + text2 + value + mByteToRead;
            byte[] array = StrToByte(text3);
            if (mPrint)
            {
                Console.WriteLine("PLCRead:" + text3);
            }

            int num2 = Convert.ToInt32(mByteToRead, 16);
            if (text2 == "01")
            {
                num2 = ((num2 % 8 == 0) ? (num2 / 8) : (num2 / 8 + 1));
                num2 += 5;
            }
            else
            {
                num2 = num2 * 2 + 5;
            }

            byte[] array2 = new byte[num2];
            string text4 = "";
            lock (SerialLock)
            {
                SerialPort1.ReadExisting();
                SerialPort1.Write(array, 0, array.Length);
                int bytesToRead = SerialPort1.BytesToRead;
                int num3 = 0;
                while (bytesToRead < num2)
                {
                    bytesToRead = SerialPort1.BytesToRead;
                    Thread.Sleep(1);
                    num3++;
                    if (num3 > 1000)
                    {
                        SerialPort1.ReadExisting();
                        Debug.Print("PLCRead:PLC没有回应！");
                        return "";
                    }
                }

                SerialPort1.Read(array2, 0, num2);
            }

            for (int i = 0; i < num2; i++)
            {
                text4 += array2[i].ToString("X2");
            }

            if (mPrint)
            {
                Console.WriteLine("RR:" + text4);
            }

            OnReceive(text4);
            if (text4.Contains(mDevIndex + text2))
            {
                int num = 2 * Convert.ToInt32(text4.Substring(4, 2), 16);
                string text5 = text4.Substring(6, num);
                if (text == "D")
                {
                    for (int j = 1; j < num / 8 + 1; j++)
                    {
                        string value2 = text5.Substring((j - 1) * 8, 4);
                        text5 = text5.Insert(8 * j, value2);
                        text5 = text5.Remove((j - 1) * 8, 4);
                    }
                }

                if (mHex)
                {
                    text5 = "0x" + text5;
                }

                if (mPrint)
                {
                    Console.WriteLine("value:" + text5);
                }

                return text5;
            }

            Debug.Print("ReadBad");
            return "";
        }

        private int CRC_Verify(byte[] cBuffer, int iBufLen)
        {
            int num = 65535;
            int num2 = 40961;
            for (int i = 0; i < iBufLen; i++)
            {
                num ^= cBuffer[i];
                for (int j = 0; j < 8; j++)
                {
                    num = (((num & 1) == 0) ? (num >> 1) : ((num >> 1) ^ num2));
                }
            }

            return num;
        }

        private byte[] StrToByte(string mStr)
        {
            int num = 65535;
            int num2 = 40961;
            mStr = mStr.Trim();
            int num3 = mStr.Length / 2;
            byte[] array = new byte[num3 + 2];
            for (int i = 0; i < num3; i++)
            {
                string value = mStr.Substring(i * 2, 2);
                array[i] = Convert.ToByte(value, 16);
                num ^= array[i];
                for (int j = 0; j < 8; j++)
                {
                    num = (((num & 1) == 0) ? (num >> 1) : ((num >> 1) ^ num2));
                }
            }

            string text = num.ToString("X4");
            array[num3] = Convert.ToByte(text.Substring(2, 2), 16);
            array[num3 + 1] = Convert.ToByte(text.Substring(0, 2), 16);
            string text2 = "";
            for (int k = 0; k < array.Length; k++)
            {
                text2 = text2 + array[k].ToString("X2") + " ";
            }

            return array;
        }
    }

    public class FX3u_ModbusRTU
    {
        private bool mClose = false;

        public SerialPort SerialPort1;

        private object SerialLock = new object();

        private bool mPrint = false;

        public bool mState;

        private int mTime = 100;

        public bool Close
        {
            get
            {
                return mClose;
            }
            set
            {
                mClose = value;
            }
        }

        public bool Print
        {
            get
            {
                return mPrint;
            }
            set
            {
                mPrint = value;
            }
        }

        public bool State
        {
            get
            {
                return mState;
            }
            set
            {
                if (mState != value)
                {
                    mState = value;
                    if (this.StateChanged != null)
                    {
                        this.StateChanged(this, mState);
                    }
                }
            }
        }

        public event EventHandler<bool> StateChanged;

        public FX3u_ModbusRTU(string PortName, int BaudRate, Parity Parity, int DataBits, StopBits StopBits)
        {
            SerialPort1 = new SerialPort();
            SerialPort1.PortName = PortName;
            SerialPort1.BaudRate = BaudRate;
            SerialPort1.Parity = Parity;
            SerialPort1.DataBits = DataBits;
            SerialPort1.StopBits = StopBits;
        }

        public void UpdateSerial(string PortName, int BaudRate, Parity Parity, int DataBits, StopBits StopBits)
        {
            try
            {
                if (SerialPort1.IsOpen)
                {
                    SerialPort1.Close();
                }

                SerialPort1 = new SerialPort();
                SerialPort1.PortName = PortName;
                SerialPort1.BaudRate = BaudRate;
                SerialPort1.Parity = Parity;
                SerialPort1.DataBits = DataBits;
                SerialPort1.StopBits = StopBits;
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
            }
        }

        public void Connect()
        {
            try
            {
                if (SerialPort1.PortName != "" && !SerialPort1.IsOpen)
                {
                    SerialPort1.Open();
                    State = true;
                }
            }
            catch (Exception ex)
            {
                Debug.Print(ex.Message);
            }
        }

        public bool ReConnect()
        {
            while (SerialPort1.PortName != "" && !SerialPort1.IsOpen && !mClose)
            {
                try
                {
                    SerialPort1.Open();
                    State = true;
                }
                catch (Exception ex)
                {
                    State = false;
                    Thread.Sleep(mTime);
                    Debug.Print("ReConnect:" + ex.Message + mTime);
                    mTime = ((mTime < 1000) ? (mTime + 50) : 1000);
                }
            }

            return true;
        }

        public void Closed()
        {
            try
            {
                mClose = true;
                if (SerialPort1.IsOpen)
                {
                    SerialPort1.Close();
                }
            }
            catch
            {
            }
        }

        public string PLCInversion(int mData)
        {
            return Convert.ToInt32(((mData & 0xFFFF) << 16) + ((mData & 0xFFFF0000u) >> 16)).ToString("X8");
        }

        public async void PLCWriteBitAsync(string mDevIndex, string mDevAdd, string mByteIndex, string mDevData)
        {
            Func<Task> taskFunc = () => Task.Run(delegate
            {
                try
                {
                    PLCWriteBit(mDevIndex, mDevAdd, mByteIndex, mDevData);
                }
                catch (Exception ex)
                {
                    Trace.Write(ex.Message, "WritePLCAsync");
                }
            });
            await taskFunc();
        }

        public bool PLCWriteBit(string mDevIndex, string mDevAdd, string mByteIndex, string mDevData)
        {
            if (!SerialPort1.IsOpen)
            {
                ReConnect();
            }

            if (mDevAdd == "")
            {
                return false;
            }

            if (mDevData == "")
            {
                return false;
            }

            string text = mDevAdd.Substring(0, 1);
            string value = mDevAdd.Replace(text, "");
            string text2;
            switch (text)
            {
                case "M":
                    {
                        text2 = "0F";
                        int num = Convert.ToInt32(value);
                        if (num >= 8000)
                        {
                            num += -320;
                        }

                        value = num.ToString("X4");
                        break;
                    }
                case "X":
                    {
                        text2 = "0F";
                        int num = Convert.ToInt32(value, 8);
                        value = (num + 13312).ToString("X4");
                        break;
                    }
                case "Y":
                    {
                        text2 = "0F";
                        int num = Convert.ToInt32(value, 8);
                        value = (num + 13056).ToString("X4");
                        break;
                    }
                case "S":
                    {
                        text2 = "0F";
                        int num = Convert.ToInt32(value);
                        value = (num + 8192).ToString("X4");
                        break;
                    }
                default:
                    return false;
            }

            string text3 = mDevIndex + text2 + value + mByteIndex + (mDevData.Length / 2).ToString("X2") + mDevData;
            byte[] array = StrToByte(text3);
            if (mPrint)
            {
                Console.WriteLine("PLCWriteBit:" + text3);
            }

            string text4 = "";
            int num2 = 8;
            byte[] array2 = new byte[num2];
            lock (SerialLock)
            {
                SerialPort1.ReadExisting();
                SerialPort1.Write(array, 0, array.Length);
                int bytesToRead = SerialPort1.BytesToRead;
                int num3 = 0;
                while (bytesToRead < num2)
                {
                    bytesToRead = SerialPort1.BytesToRead;
                    Thread.Sleep(1);
                    num3++;
                    if (num3 > 1000)
                    {
                        SerialPort1.ReadExisting();
                        Debug.Print("PLCWriteStr:PLC没有回应！");
                        return false;
                    }
                }

                SerialPort1.Read(array2, 0, num2);
            }

            for (int i = 0; i < num2; i++)
            {
                text4 += array2[i].ToString("X2");
            }

            if (mPrint)
            {
                Console.WriteLine("WWB:" + text4);
            }

            if (text3.Contains(text4.Remove(12)))
            {
                return true;
            }

            Debug.Print("写入失败！");
            return false;
        }

        public async void PLCWriteStrAsync(string mDevIndex, string mDevAdd, string mDevData)
        {
            Func<Task> taskFunc = () => Task.Run(delegate
            {
                try
                {
                    PLCWriteStr(mDevIndex, mDevAdd, mDevData);
                }
                catch (Exception ex)
                {
                    Trace.Write(ex.Message, "WritePLCAsync");
                }
            });
            await taskFunc();
        }

        public bool PLCWriteStr(string mDevIndex, string mDevAdd, string mDevData)
        {
            if (!SerialPort1.IsOpen)
            {
                ReConnect();
            }

            if (mDevAdd == "")
            {
                return false;
            }

            if (mDevData == "")
            {
                return false;
            }

            string oldValue = mDevAdd.Substring(0, 1);
            string value = mDevAdd.Replace(oldValue, "");
            string text = "10";
            value = Convert.ToInt32(value).ToString("X4");
            int length = mDevData.Length;
            string text2 = (length / 4).ToString("X4") + (length / 2).ToString("X2");
            string text3 = mDevIndex + text + value + text2 + mDevData;
            byte[] array = StrToByte(text3);
            if (mPrint)
            {
                Console.WriteLine("PLCWriteStr:" + text3);
            }

            string text4 = "";
            int num = 8;
            byte[] array2 = new byte[num];
            lock (SerialLock)
            {
                SerialPort1.ReadExisting();
                SerialPort1.Write(array, 0, array.Length);
                int bytesToRead = SerialPort1.BytesToRead;
                int num2 = 0;
                while (bytesToRead < num)
                {
                    bytesToRead = SerialPort1.BytesToRead;
                    Thread.Sleep(1);
                    num2++;
                    if (num2 > 1000)
                    {
                        SerialPort1.ReadExisting();
                        Debug.Print("PLCWriteStr:PLC没有回应！");
                        return false;
                    }
                }

                SerialPort1.Read(array2, 0, num);
            }

            for (int i = 0; i < num; i++)
            {
                text4 += array2[i].ToString("X2");
            }

            if (mPrint)
            {
                Console.WriteLine("WWS:" + text4);
            }

            if (text3.Contains(text4.Remove(12)))
            {
                return true;
            }

            Debug.Print("写入失败！");
            return false;
        }

        public async void PLCWriteAsync(string mDevIndex, string mDevAdd, string mDevData)
        {
            Func<Task> taskFunc = () => Task.Run(delegate
            {
                try
                {
                    PLCWrite(mDevIndex, mDevAdd, mDevData);
                }
                catch (Exception ex)
                {
                    Trace.Write(ex.Message, "WritePLCAsync");
                }
            });
            await taskFunc();
        }

        public bool PLCWrite(string mDevIndex, string mDevAdd, string mDevData)
        {
            if (!SerialPort1.IsOpen)
            {
                ReConnect();
            }

            if (mDevAdd == "")
            {
                return false;
            }

            if (mDevData == "")
            {
                return false;
            }

            string text = mDevAdd.Substring(0, 1);
            string value = mDevAdd.Replace(text, "");
            string text2;
            int num;
            switch (text)
            {
                case "M":
                    text2 = "05";
                    num = Convert.ToInt32(value);
                    if (num >= 8000)
                    {
                        num += -320;
                    }

                    value = num.ToString("X4");
                    break;
                case "X":
                    text2 = "05";
                    num = Convert.ToInt32(value, 8);
                    value = (num + 13312).ToString("X4");
                    break;
                case "Y":
                    text2 = "05";
                    num = Convert.ToInt32(value, 8);
                    value = (num + 13056).ToString("X4");
                    break;
                case "S":
                    text2 = "05";
                    num = Convert.ToInt32(value);
                    value = (num + 8192).ToString("X4");
                    break;
                case "D":
                    text2 = "10";
                    value = Convert.ToInt32(value).ToString("X4");
                    break;
                case "W":
                    text2 = "06";
                    value = Convert.ToInt32(value).ToString("X4");
                    break;
                default:
                    return false;
            }

            num = Convert.ToInt32(mDevData, 16);
            string text4;
            if (text == "D")
            {
                string text3 = num.ToString("X8");
                string value2 = text3.Substring(0, 4);
                text3 = text3.Insert(8, value2);
                text3 = text3.Remove(0, 4);
                text4 = mDevIndex + text2 + value + "000204" + text3;
            }
            else
            {
                string text3 = num.ToString("X4");
                text4 = mDevIndex + text2 + value + text3;
            }

            byte[] array = StrToByte(text4);
            if (mPrint)
            {
                Console.WriteLine("PLCWrite:" + text4);
            }

            string text5 = "";
            int num2 = 8;
            byte[] array2 = new byte[num2];
            lock (SerialLock)
            {
                SerialPort1.ReadExisting();
                SerialPort1.Write(array, 0, array.Length);
                int bytesToRead = SerialPort1.BytesToRead;
                int num3 = 0;
                while (bytesToRead < num2)
                {
                    bytesToRead = SerialPort1.BytesToRead;
                    Thread.Sleep(1);
                    num3++;
                    if (num3 > 1000)
                    {
                        SerialPort1.ReadExisting();
                        Debug.Print("PLCWriteStr:PLC没有回应！");
                        return false;
                    }
                }

                SerialPort1.Read(array2, 0, num2);
            }

            for (int i = 0; i < num2; i++)
            {
                text5 += array2[i].ToString("X2");
            }

            if (mPrint)
            {
                Console.WriteLine("WW:" + text5);
            }

            if (text4.Contains(text5.Remove(12)))
            {
                return true;
            }

            Debug.Print("写入失败！");
            return false;
        }

        public string PLCRead(string mDevIndex, string mDevAdd, string mByteToRead = "0001", bool mHex = false)
        {
            if (!SerialPort1.IsOpen)
            {
                ReConnect();
            }

            if (mDevAdd == null)
            {
                return "";
            }

            if (mDevAdd.Length < 2)
            {
                return "";
            }

            string text = mDevAdd.Substring(0, 1);
            string value = mDevAdd.Replace(text, "");
            string text2;
            switch (text)
            {
                case "M":
                    {
                        text2 = "01";
                        int num = Convert.ToInt32(value);
                        if (num >= 8000)
                        {
                            num += -320;
                        }

                        value = num.ToString("X4");
                        break;
                    }
                case "X":
                    {
                        text2 = "01";
                        int num = Convert.ToInt32(value, 8);
                        value = (num + 13312).ToString("X4");
                        break;
                    }
                case "Y":
                    {
                        text2 = "01";
                        int num = Convert.ToInt32(value, 8);
                        value = (num + 13056).ToString("X4");
                        break;
                    }
                case "S":
                    {
                        text2 = "01";
                        int num = Convert.ToInt32(value);
                        value = (num + 8192).ToString("X4");
                        break;
                    }
                case "D":
                    text2 = "03";
                    value = Convert.ToInt32(value).ToString("X4");
                    mByteToRead = (Convert.ToInt32(mByteToRead, 16) * 2).ToString("X4");
                    break;
                case "W":
                    text2 = "03";
                    value = Convert.ToInt32(value).ToString("X4");
                    break;
                default:
                    return "";
            }

            string text3 = mDevIndex + text2 + value + mByteToRead;
            byte[] array = StrToByte(text3);
            if (mPrint)
            {
                Console.WriteLine("PLCRead:" + text3);
            }

            int num2 = Convert.ToInt32(mByteToRead, 16);
            if (text2 == "01")
            {
                num2 = ((num2 % 8 == 0) ? (num2 / 8) : (num2 / 8 + 1));
                num2 += 5;
            }
            else
            {
                num2 = num2 * 2 + 5;
            }

            byte[] array2 = new byte[num2];
            string text4 = "";
            lock (SerialLock)
            {
                SerialPort1.ReadExisting();
                SerialPort1.Write(array, 0, array.Length);
                int bytesToRead = SerialPort1.BytesToRead;
                int num3 = 0;
                while (bytesToRead < num2)
                {
                    bytesToRead = SerialPort1.BytesToRead;
                    Thread.Sleep(1);
                    num3++;
                    if (num3 > 1000)
                    {
                        SerialPort1.ReadExisting();
                        Debug.Print("PLCRead:PLC没有回应！");
                        return "";
                    }
                }

                SerialPort1.Read(array2, 0, num2);
            }

            for (int i = 0; i < num2; i++)
            {
                text4 += array2[i].ToString("X2");
            }

            if (mPrint)
            {
                Console.WriteLine("RR:" + text4);
            }

            if (text4.Contains(mDevIndex + text2))
            {
                int num = 2 * Convert.ToInt32(text4.Substring(4, 2), 16);
                string text5 = text4.Substring(6, num);
                if (text == "D")
                {
                    for (int j = 1; j < num / 8 + 1; j++)
                    {
                        string value2 = text5.Substring((j - 1) * 8, 4);
                        text5 = text5.Insert(8 * j, value2);
                        text5 = text5.Remove((j - 1) * 8, 4);
                    }
                }

                if (mHex)
                {
                    text5 = "0x" + text5;
                }

                if (mPrint)
                {
                    Console.WriteLine("value:" + text5);
                }

                return text5;
            }

            Debug.Print("ReadBad");
            return "";
        }

        private int CRC_Verify(byte[] cBuffer, int iBufLen)
        {
            int num = 65535;
            int num2 = 40961;
            for (int i = 0; i < iBufLen; i++)
            {
                num ^= cBuffer[i];
                for (int j = 0; j < 8; j++)
                {
                    num = (((num & 1) == 0) ? (num >> 1) : ((num >> 1) ^ num2));
                }
            }

            return num;
        }

        private byte[] StrToByte(string mStr)
        {
            int num = 65535;
            int num2 = 40961;
            mStr = mStr.Trim();
            int num3 = mStr.Length / 2;
            byte[] array = new byte[num3 + 2];
            for (int i = 0; i < num3; i++)
            {
                string value = mStr.Substring(i * 2, 2);
                array[i] = Convert.ToByte(value, 16);
                num ^= array[i];
                for (int j = 0; j < 8; j++)
                {
                    num = (((num & 1) == 0) ? (num >> 1) : ((num >> 1) ^ num2));
                }
            }

            string text = num.ToString("X4");
            array[num3] = Convert.ToByte(text.Substring(2, 2), 16);
            array[num3 + 1] = Convert.ToByte(text.Substring(0, 2), 16);
            string text2 = "";
            for (int k = 0; k < array.Length; k++)
            {
                text2 = text2 + array[k].ToString("X2") + " ";
            }

            return array;
        }
    }

    public class Panasonic_Mewtocol
    {
        private bool mClose = false;

        public SerialPort SerialPort1;

        private object SerialLock = new object();

        private bool mPrint = false;

        public bool mState;

        private int mTime = 100;

        public bool Close
        {
            get
            {
                return mClose;
            }
            set
            {
                mClose = value;
            }
        }

        public bool Print
        {
            get
            {
                return mPrint;
            }
            set
            {
                mPrint = value;
            }
        }

        public bool State
        {
            get
            {
                return mState;
            }
            set
            {
                if (mState != value)
                {
                    mState = value;
                    if (this.StateChanged != null)
                    {
                        this.StateChanged(this, null);
                    }
                }
            }
        }

        public event EventHandler StateChanged;

        public event EventHandler<string> Receive;

        public void OnReceive(string str)
        {
            if (this.Receive != null)
            {
                this.Receive(null, str);
            }
        }

        public Panasonic_Mewtocol(string PortName, int BaudRate, Parity Parity, int DataBits, StopBits StopBits)
        {
            SerialPort1 = new SerialPort();
            SerialPort1.PortName = PortName;
            SerialPort1.BaudRate = BaudRate;
            SerialPort1.Parity = Parity;
            SerialPort1.DataBits = DataBits;
            SerialPort1.StopBits = StopBits;
            SerialPort1.ReadTimeout = 1000;
            SerialPort1.WriteTimeout = 1000;
        }

        public void Connect()
        {
            try
            {
                if (SerialPort1.PortName != "" && !SerialPort1.IsOpen)
                {
                    SerialPort1.Open();
                    State = true;
                }
            }
            catch (Exception ex)
            {
                Debug.Print(ex.Message);
            }
        }

        public bool ReConnect()
        {
            while (SerialPort1.PortName != "" && !SerialPort1.IsOpen && !mClose)
            {
                try
                {
                    SerialPort1.Open();
                    State = true;
                }
                catch (Exception ex)
                {
                    Thread.Sleep(mTime);
                    Debug.Print("ReConnect:" + ex.Message + mTime);
                    mTime = ((mTime < 1000) ? (mTime + 50) : 1000);
                }
            }

            return true;
        }

        public void Closed()
        {
            try
            {
                mClose = true;
                if (SerialPort1.IsOpen)
                {
                    SerialPort1.Close();
                }
            }
            catch
            {
            }
        }

        public string PLCInversion(int mData)
        {
            return Convert.ToInt32(((mData & 0xFFFF) << 16) + ((mData & 0xFFFF0000u) >> 16)).ToString("X8");
        }

        public bool PLCWriteBit(string mDevIndex, string mDevAdd, string mByteIndex, string mDevData)
        {
            if (!SerialPort1.IsOpen)
            {
                ReConnect();
            }

            if (mDevAdd == "")
            {
                return false;
            }

            if (mDevData == "")
            {
                return false;
            }

            string text = mDevAdd.Substring(0, 1);
            string value = mDevAdd.Replace(text, "");
            string text2;
            switch (text)
            {
                case "M":
                    {
                        text2 = "0F";
                        int num = Convert.ToInt32(value);
                        value = ((num <= 1535) ? (num + 2048) : (num + 43520)).ToString("X4");
                        break;
                    }
                case "X":
                    {
                        text2 = "0F";
                        int num = Convert.ToInt32(value, 8);
                        value = (num + 1024).ToString("X4");
                        break;
                    }
                case "Y":
                    {
                        text2 = "0F";
                        int num = Convert.ToInt32(value, 8);
                        value = (num + 1280).ToString("X4");
                        break;
                    }
                case "S":
                    text2 = "0F";
                    value = Convert.ToInt32(value).ToString("X4");
                    break;
                default:
                    return false;
            }

            string str = mDevIndex + text2 + value + mByteIndex + (mDevData.Length / 2).ToString("X2") + mDevData;
            str = ":" + LRC(str) + Environment.NewLine;
            if (mPrint)
            {
                Debug.Print("PLCWriteBit:" + str);
            }

            string text3 = "";
            lock (SerialLock)
            {
                SerialPort1.Write(str);
                try
                {
                    text3 = SerialPort1.ReadLine();
                    OnReceive(text3);
                }
                catch (Exception ex)
                {
                    Debug.Print(ex.Message);
                    return false;
                }
            }

            if (mPrint)
            {
                Debug.Print("WWB:" + text3);
            }

            if (str.Contains(text3.Remove(13)))
            {
                return true;
            }

            Debug.Print("写入失败！");
            return false;
        }

        public bool PLCWriteStr(string mDevIndex, string mDevAdd, string mDevData)
        {
            if (!SerialPort1.IsOpen)
            {
                ReConnect();
            }

            if (mDevAdd == "")
            {
                return false;
            }

            if (mDevData == "")
            {
                return false;
            }

            string oldValue = mDevAdd.Substring(0, 1);
            string value = mDevAdd.Replace(oldValue, "");
            string text = "10";
            int num = Convert.ToInt32(value);
            value = ((num <= 4095) ? (num + 4096) : (num + 32768)).ToString("X4");
            num = mDevData.Length;
            string text2 = (num / 4).ToString("X4") + (num / 2).ToString("X2");
            string str = mDevIndex + text + value + text2 + mDevData;
            str = ":" + LRC(str) + Environment.NewLine;
            if (mPrint)
            {
                Debug.Print("PLCWriteStr:" + str);
            }

            string text3 = "";
            lock (SerialLock)
            {
                SerialPort1.Write(str);
                try
                {
                    text3 = SerialPort1.ReadLine();
                    OnReceive(text3);
                }
                catch (Exception ex)
                {
                    Debug.Print("PLCWriteStr:" + ex.Message);
                    return false;
                }
            }

            if (mPrint)
            {
                Debug.Print("WWS:" + text3);
            }

            if (str.Contains(text3.Remove(13)))
            {
                return true;
            }

            Debug.Print("写入失败！");
            return false;
        }

        public async void PLCWriteAsync(string mDevIndex, string mDevAdd, string mDevData)
        {
            Task taskFunc = Task.Run(delegate
            {
                try
                {
                    PLCWrite(mDevIndex, mDevAdd, mDevData);
                    State = true;
                }
                catch
                {
                    State = false;
                }
            });
            await taskFunc;
        }

        public bool PLCWrite(string mDevIndex, string mDevAdd, string mDevData)
        {
            if (!SerialPort1.IsOpen)
            {
                ReConnect();
            }

            if (mDevAdd == "")
            {
                return false;
            }

            if (mDevData == "")
            {
                return false;
            }

            string text = mDevAdd.Substring(0, 1);
            string value = mDevAdd.Replace(text, "");
            string text2;
            int num;
            switch (text)
            {
                case "M":
                    text2 = "#WCSR";
                    value = Convert.ToInt32(value).ToString("X4");
                    break;
                case "X":
                    text2 = "05";
                    num = Convert.ToInt32(value, 8);
                    value = (num + 1024).ToString("X4");
                    break;
                case "Y":
                    text2 = "05";
                    num = Convert.ToInt32(value, 8);
                    value = (num + 1280).ToString("X4");
                    break;
                case "S":
                    text2 = "05";
                    value = Convert.ToInt32(value).ToString("X4");
                    break;
                case "D":
                    text2 = "10";
                    num = Convert.ToInt32(value);
                    value = ((num <= 4095) ? (num + 4096) : (num + 32768)).ToString("X4");
                    break;
                case "W":
                    text2 = "06";
                    num = Convert.ToInt32(value);
                    value = ((num <= 4095) ? (num + 4096) : (num + 32768)).ToString("X4");
                    break;
                default:
                    return false;
            }

            num = Convert.ToInt32(mDevData, 16);
            string text4;
            if (text == "D")
            {
                string text3 = num.ToString("X8");
                string value2 = text3.Substring(0, 4);
                text3 = text3.Insert(8, value2);
                text3 = text3.Remove(0, 4);
                text4 = mDevIndex + text2 + value + text3;
            }
            else
            {
                string text3 = num.ToString("X4");
                text4 = "%" + mDevIndex + text2 + value + mDevData;
            }

            text4 += ChkBcc(text4);
            if (mPrint)
            {
                Debug.Print("PLCWrite:" + text4);
            }

            string text5 = "";
            lock (SerialLock)
            {
                SerialPort1.ReadExisting();
                SerialPort1.Write(text4 + "\r");
                text5 = SerialPort1.ReadTo("\r");
                OnReceive(text5);
            }

            if (mPrint)
            {
                Debug.Print("WW:" + text5);
            }

            if (text5.Length >= 6 && text5.Substring(4, 2) == "WC")
            {
                Debug.Print("写入成功！");
                return true;
            }

            Debug.Print("写入失败！");
            return false;
        }

        public string PLCRead(string mDevIndex, string mDevAdd, string mByteToRead = "0001", bool mHex = false)
        {
            if (!SerialPort1.IsOpen)
            {
                ReConnect();
            }

            if (mDevAdd == null)
            {
                return "";
            }

            if (mDevAdd.Length < 2)
            {
                return "";
            }

            string text = mDevAdd.Substring(0, 1);
            string value = mDevAdd.Replace(text, "");
            string text2;
            switch (text)
            {
                case "M":
                    text2 = "#RCSR";
                    value = Convert.ToInt32(value).ToString("X4");
                    break;
                case "X":
                    {
                        text2 = "02";
                        int num = Convert.ToInt32(value, 8);
                        value = (num + 1024).ToString("X4");
                        break;
                    }
                case "Y":
                    {
                        text2 = "01";
                        int num = Convert.ToInt32(value, 8);
                        value = (num + 1280).ToString("X4");
                        break;
                    }
                case "S":
                    text2 = "01";
                    value = Convert.ToInt32(value).ToString("X4");
                    break;
                case "D":
                    {
                        text2 = "03";
                        int num = Convert.ToInt32(value);
                        value = ((num <= 4095) ? (num + 4096) : (num + 32768)).ToString("X4");
                        mByteToRead = (Convert.ToInt32(mByteToRead, 16) * 2).ToString("X4");
                        break;
                    }
                case "W":
                    {
                        text2 = "03";
                        int num = Convert.ToInt32(value);
                        value = ((num <= 4095) ? (num + 4096) : (num + 32768)).ToString("X4");
                        break;
                    }
                default:
                    return "";
            }

            string text3 = "%" + mDevIndex + text2 + value;
            text3 += ChkBcc(text3);
            if (mPrint)
            {
                Debug.Print("PLCRead:" + text3);
            }

            string text4 = "";
            lock (SerialLock)
            {
                SerialPort1.ReadExisting();
                SerialPort1.Write(text3 + "\r");
                text4 = SerialPort1.ReadTo("\r");
                OnReceive(text4);
            }

            if (mPrint)
            {
                Debug.Print("RR:" + text4);
            }

            if (text4.Substring(4, 2) == "RC")
            {
                string text5 = text4.Substring(6, 1);
                if (mPrint)
                {
                    Debug.Print("Data:" + text5);
                }

                return text5;
            }

            Debug.Print("ReadBad");
            return "";
        }

        public float ToFloat(string str)
        {
            try
            {
                byte[] array = new byte[4];
                array[3] = Convert.ToByte(str.Substring(0, 2), 16);
                array[2] = Convert.ToByte(str.Substring(2, 2), 16);
                array[1] = Convert.ToByte(str.Substring(4, 2), 16);
                array[0] = Convert.ToByte(str.Substring(6, 2), 16);
                return BitConverter.ToSingle(array, 0);
            }
            catch
            {
            }

            return 0f;
        }

        private string LRC(string str)
        {
            int length = str.Length;
            long num = 0L;
            int num2;
            for (num2 = 0; num2 < length; num2++)
            {
                string value = str.Substring(num2, 2);
                num += Convert.ToInt32(value, 16);
                num2++;
            }

            num &= 0xFF;
            if (num == 0)
            {
                return str + "00";
            }

            string text = (255 - num + 1).ToString("X2");
            return str + text;
        }

        private string ChkBcc(string chkstring)
        {
            int num = 0;
            string text = "";
            for (int i = 0; i < chkstring.Length; i++)
            {
                num ^= Asc(chkstring.Substring(i, 1));
            }

            text = Convert.ToString(num, 16);
            if (text.Length == 1)
            {
                text = "0" + text;
            }

            return text.Substring(text.Length - 2, 2).ToUpper();
        }

        private int Asc(string c)
        {
            if (c.Length == 1)
            {
                ASCIIEncoding aSCIIEncoding = new ASCIIEncoding();
                return aSCIIEncoding.GetBytes(c)[0];
            }

            return 0;
        }

        private string Convert2To16(string s)
        {
            return $"{Convert.ToInt32(s, 2):x}".ToUpper();
        }

        private string ArrayReverse(string text)
        {
            char[] array = text.ToCharArray();
            Array.Reverse(array);
            return new string(array);
        }
    }

    public class MelsecNet
    {
    }

}
