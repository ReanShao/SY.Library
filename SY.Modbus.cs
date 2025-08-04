using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SY.Modbus
{
    public class SY_Modbus
    {
        public int ReceiveTimeout = 1000;

        public int SendTimeout = 1000;

        public int Protocol_Timeout = 1000;

        public string Link_Name { get; set; }

        public virtual event EventHandler<string> ConnectStateChanged;

        public virtual event EventHandler<bool> ModbusStateChanged;

        public virtual async void StartConnect()
        {
        }

        public virtual async void Close()
        {
        }

        public virtual int[] ModbusRead(int mDevIndex, int mFunction, int mDevAdd, int mDataToRead = 1)
        {
            return null;
        }

        public virtual bool ModbusWrite(int mDevIndex, int mFunction, int mDevAdd, int[] mDataToWrite)
        {
            return false;
        }

        public int ToDWord(int _L, int _H)
        {
            return (_L & 0xFFFF) + ((_H & 0xFFFF) << 16);
        }

        public int[] ToWord(int _DWord)
        {
            return new int[2]
            {
                _DWord & 0xFFFF,
                (_DWord >> 16) & 0xFFFF
            };
        }

        public float ToFloat(string _Hex)
        {
            try
            {
                byte[] array = new byte[4];
                array[3] = Convert.ToByte(_Hex.Substring(0, 2), 16);
                array[2] = Convert.ToByte(_Hex.Substring(2, 2), 16);
                array[1] = Convert.ToByte(_Hex.Substring(4, 2), 16);
                array[0] = Convert.ToByte(_Hex.Substring(6, 2), 16);
                return BitConverter.ToSingle(array, 0);
            }
            catch
            {
            }

            return 0f;
        }

        public string ToHex(float _Float)
        {
            string text = "";
            try
            {
                byte[] bytes = BitConverter.GetBytes(_Float);
                for (int i = 0; i < bytes.Length; i++)
                {
                    text = bytes[i].ToString("X2") + text;
                }
            }
            catch
            {
            }

            return text;
        }
    }


    public class SYModbusTCP:SY_Modbus
    {
        public Socket SYSocket;

        public string RemoteIPAddress = "LocalHost";

        public int RemoteIPPort = 502;

        public string LocalIPAddress = "Any";

        public int LocalIPPort = 0;

        public new int ReceiveTimeout = 1000;

        public new int SendTimeout = 1000;

        public new int Protocol_Timeout = 1000;

        public bool ReConnect = true;

        public bool Print = false;

        private object TCPLock = new object();

        private object TCPRecLock = new object();

        private string TCPRecStr = "";

        private string mConnectState = "Idle";

        private bool mModbusState = false;

        private bool HasStartTCPConnect = false;

        private bool HasStartTCPReceive = false;

        private int Modbus_Index = 0;

        private string _ConnectState
        {
            get
            {
                return mConnectState;
            }
            set
            {
                if (!(mConnectState != value))
                {
                    return;
                }

                mConnectState = value;
                if (ConnectStateChanged != null)
                {
                    ConnectStateChanged(null, mConnectState);
                }

                if (mConnectState == "Faulted")
                {
                    if (ReConnect)
                    {
                        StartConnect();
                    }
                }
                else if (mConnectState == "Connected")
                {
                    StartTCPReceive();
                }
            }
        }

        private bool _ModbusState
        {
            get
            {
                return mModbusState;
            }
            set
            {
                if (mModbusState != value)
                {
                    mModbusState = value;
                    if (ModbusStateChanged != null)
                    {
                        ModbusStateChanged(null, mModbusState);
                    }

                    if (mModbusState)
                    {
                    }
                }
            }
        }

        public string ConnectState => mConnectState;

        public bool ModbusState => mModbusState;

        public override event EventHandler<string> ConnectStateChanged;

        public override event EventHandler<bool> ModbusStateChanged;

        public SYModbusTCP(string _RemoteIPAddress = "LocalHost", int _RemoteIPPort = 502, string _LocalIPAddress = "Any", int _LocalIPPort = 0, int _ReceiveTimeout = 1000, int _SendTimeout = 1000, bool _ReConnect = true, bool _Print = false)
        {
            RemoteIPAddress = _RemoteIPAddress;
            RemoteIPPort = _RemoteIPPort;
            LocalIPAddress = _LocalIPAddress;
            LocalIPPort = _LocalIPPort;
            ReceiveTimeout = _ReceiveTimeout;
            SendTimeout = _SendTimeout;
            ReConnect = _ReConnect;
            Print = _Print;
        }

        private void SetKeepAlive(int KeepAlive, int KeepAliveTime, int KeepAliveInterval)
        {
            uint structure = 0u;
            byte[] array = new byte[Marshal.SizeOf(structure) * 3];
            BitConverter.GetBytes((uint)KeepAlive).CopyTo(array, 0);
            BitConverter.GetBytes((uint)KeepAliveTime).CopyTo(array, Marshal.SizeOf(structure));
            BitConverter.GetBytes((uint)KeepAliveInterval).CopyTo(array, Marshal.SizeOf(structure) * 2);
            SYSocket.IOControl(IOControlCode.KeepAliveValues, array, null);
        }

        public override async void StartConnect()
        {
            await Task.Delay(10);
            if (HasStartTCPConnect)
            {
                return;
            }

            HasStartTCPConnect = true;
            if (_ConnectState == "Idle" || _ConnectState == "Closed" || _ConnectState == "Faulted")
            {
                SYSocket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            }

            SYSocket.ReceiveTimeout = ReceiveTimeout;
            SYSocket.SendTimeout = SendTimeout;
            SetKeepAlive(1, 1000, 100);
            int mTime = 100;
            bool TempConnected = false;
            while (_ConnectState != "Connected" && _ConnectState != "Closing" && HasStartTCPConnect)
            {
                _ConnectState = "Connecting";
                Task Task_Connect = Task.Run(delegate
                {
                    try
                    {
                        if (LocalIPPort != 0 && !SYSocket.IsBound)
                        {
                            SYSocket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.DontLinger, optionValue: false);
                            IPEndPoint localEP = ((!(LocalIPAddress == "Any")) ? new IPEndPoint(IPAddress.Parse(LocalIPAddress), LocalIPPort) : new IPEndPoint(IPAddress.Any, LocalIPPort));
                            SYSocket.Bind(localEP);
                        }

                        SYSocket.Connect(RemoteIPAddress, RemoteIPPort);
                        TempConnected = true;
                        Console.WriteLine("连接成功！");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine("ReConnect:" + ex.Message + ",将在" + mTime + "ms后重试！");
                        Thread.Sleep(mTime);
                        mTime = ((mTime < 1000) ? (mTime + 50) : 1000);
                    }
                });
                await Task_Connect;
                if (TempConnected)
                {
                    if (SYSocket.Connected)
                    {
                        _ConnectState = "Connected";        
                    }
                    else
                    {
                        await Task.Delay(mTime);
                    }
                }
            }

            HasStartTCPConnect = false;
            if (_ConnectState == "Closing")
            {
                _ConnectState = "Closed";
            }
        }

        public override void Close()
        {
            try
            {
                _ConnectState = "Closing";
                SYSocket.Close();
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
            }
        }

        private async void StartTCPReceive()
        {
            if (HasStartTCPReceive)
            {
                return;
            }

            HasStartTCPReceive = true;
            if (!SYSocket.Connected)
            {
                SYSocket.Close();
                _ConnectState = "Faulted";
                _ModbusState = false;
            }

            while (SYSocket.Connected)
            {
                bool TempConnected = true;
                Task TaskRec = Task.Run(delegate
                {
                    lock (TCPRecLock)
                    {
                        if (SYSocket.Poll(-1, SelectMode.SelectRead) && SYSocket.Connected)
                        {
                            try
                            {
                                if (SYSocket.Available == 0)
                                {
                                    TempConnected = false;
                                    Console.WriteLine("bytesRec == 0");
                                }
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine("TCPRecEX:" + ex.Message);
                                TempConnected = false;
                            }
                        }
                        else
                        {
                            Console.WriteLine("POLLFalse");
                            TempConnected = false;
                        }
                    }
                });
                await TaskRec;
                if (!TempConnected)
                {
                    if (_ConnectState != "Closing")
                    {
                        SYSocket.Close();
                        _ConnectState = "Faulted";
                        _ModbusState = false;
                    }
                    else
                    {
                        _ConnectState = "Closed";
                        _ModbusState = false;
                    }
                }
            }

            HasStartTCPReceive = false;
        }

        public override int[] ModbusRead(int mDevIndex, int mFunction, int mDevAdd, int mDataToRead = 1)
        {
            if (_ConnectState != "Connected")
            {
                _ModbusState = false;
                return null;
            }

            lock (TCPLock)
            {
                byte[] array = new byte[12];
                Modbus_Index++;
                if (Modbus_Index > 65535)
                {
                    Modbus_Index = 0;
                }

                array[0] = Convert.ToByte((Modbus_Index >> 8) & 0xFF);
                array[1] = Convert.ToByte(Modbus_Index & 0xFF);
                array[2] = 0;
                array[3] = 0;
                array[4] = 0;
                array[5] = 6;
                array[6] = Convert.ToByte(mDevIndex & 0xFF);
                array[7] = (byte)mFunction;
                array[8] = Convert.ToByte((mDevAdd >> 8) & 0xFF);
                array[9] = Convert.ToByte(mDevAdd & 0xFF);
                array[10] = Convert.ToByte((mDataToRead >> 8) & 0xFF);
                array[11] = Convert.ToByte(mDataToRead & 0xFF);
                int num = 0;
                if (mFunction == 1)
                {
                    int num2 = 0;
                    num2 = ((mDataToRead % 8 == 0) ? (mDataToRead / 8) : (mDataToRead / 8 + 1));
                    num = 9 + num2;
                }
                else
                {
                    num = 9 + mDataToRead * 2;
                }

                int available = SYSocket.Available;
                if (available > 0)
                {
                    byte[] buffer = new byte[available];
                    lock (TCPRecLock)
                    {
                        SYSocket.Receive(buffer);
                    }
                }

                SYSocket.Send(array);
                int available2 = SYSocket.Available;
                int num3 = 0;
                while (available2 < num)
                {
                    Thread.Sleep(1);
                    available2 = SYSocket.Available;
                    num3++;
                    if (num3 <= Protocol_Timeout || available2 >= num)
                    {
                        continue;
                    }

                    if (available2 > 0)
                    {
                        byte[] buffer2 = new byte[available2];
                        lock (TCPRecLock)
                        {
                            SYSocket.Receive(buffer2);
                        }
                    }

                    Console.WriteLine("ModbusTCPRead:没有回应!");
                    _ModbusState = false;
                    return null;
                }

                byte[] array2 = new byte[num];
                lock (TCPRecLock)
                {
                    SYSocket.Receive(array2);
                }

                if (array2[0] == Convert.ToByte((Modbus_Index >> 8) & 0xFF) && array2[1] == Convert.ToByte(Modbus_Index & 0xFF))
                {
                    int[] array3 = new int[mDataToRead];
                    for (int i = 0; i < mDataToRead; i++)
                    {
                        if (mFunction == 1)
                        {
                            array3[i] = (array2[9 + i / 8] >> i % 8) & 1;
                        }
                        else
                        {
                            array3[i] = (array2[9 + i * 2] << 8) + array2[10 + i * 2];
                        }
                    }

                    _ModbusState = true;
                    return array3;
                }

                Console.WriteLine("ModbusTCPRead:ReadBad");
                _ModbusState = false;
                return null;
            }
        }

        public override bool ModbusWrite(int mDevIndex, int mFunction, int mDevAdd, int[] mDataToWrite)
        {
            if (_ConnectState != "Connected")
            {
                _ModbusState = false;
                return false;
            }

            if (mDataToWrite == null)
            {
                return false;
            }

            lock (TCPLock)
            {
                int num = 0;
                num = ((mFunction != 15) ? (mDataToWrite.Length * 2) : ((mDataToWrite.Length % 8 == 0) ? (mDataToWrite.Length / 8) : (mDataToWrite.Length / 8 + 1)));
                byte[] array = new byte[13 + num];
                Modbus_Index++;
                if (Modbus_Index > 65535)
                {
                    Modbus_Index = 0;
                }

                array[0] = Convert.ToByte((Modbus_Index >> 8) & 0xFF);
                array[1] = Convert.ToByte(Modbus_Index & 0xFF);
                array[2] = 0;
                array[3] = 0;
                int num2 = 7;
                num2 = num + 7;
                array[4] = Convert.ToByte((num2 >> 8) & 0xFF);
                array[5] = Convert.ToByte(num2 & 0xFF);
                array[6] = Convert.ToByte(mDevIndex & 0xFF);
                array[7] = (byte)mFunction;
                array[8] = Convert.ToByte((mDevAdd >> 8) & 0xFF);
                array[9] = Convert.ToByte(mDevAdd & 0xFF);
                array[10] = Convert.ToByte((mDataToWrite.Length >> 8) & 0xFF);
                array[11] = Convert.ToByte(mDataToWrite.Length & 0xFF);
                array[12] = Convert.ToByte(num & 0xFF);
                if (mFunction == 15)
                {
                    for (int i = 0; i * 8 < mDataToWrite.Length; i++)
                    {
                        string text = "";
                        for (int j = 0; j < 8; j++)
                        {
                            text = ((j + i * 8 >= mDataToWrite.Length) ? ("0" + text) : ((mDataToWrite[j + i * 8] != 0) ? ("1" + text) : ("0" + text)));
                        }

                        array[13 + i] = Convert.ToByte(text, 2);
                    }
                }
                else
                {
                    for (int k = 0; k < mDataToWrite.Length; k++)
                    {
                        array[2 * k + 13] = Convert.ToByte((mDataToWrite[k] >> 8) & 0xFF);
                        array[2 * k + 14] = Convert.ToByte(mDataToWrite[k] & 0xFF);
                    }
                }

                int num3 = 12;
                int available = SYSocket.Available;
                if (available > 0)
                {
                    byte[] buffer = new byte[available];
                    lock (TCPRecLock)
                    {
                        SYSocket.Receive(buffer);
                    }
                }

                SYSocket.Send(array);
                int available2 = SYSocket.Available;
                int num4 = 0;
                while (available2 < num3)
                {
                    Thread.Sleep(1);
                    available2 = SYSocket.Available;
                    num4++;
                    if (num4 <= Protocol_Timeout || available2 >= num3)
                    {
                        continue;
                    }

                    if (available2 > 0)
                    {
                        byte[] buffer2 = new byte[available2];
                        lock (TCPRecLock)
                        {
                            SYSocket.Receive(buffer2);
                        }
                    }

                    Console.WriteLine("ModbusTCPWrite:没有回应!");
                    _ModbusState = false;
                    return false;
                }

                byte[] array2 = new byte[num3];
                lock (TCPRecLock)
                {
                    SYSocket.Receive(array2);
                }

                if (array2[0] == Convert.ToByte((Modbus_Index >> 8) & 0xFF) && array2[1] == Convert.ToByte(Modbus_Index & 0xFF) && array2[2] == 0 && array2[3] == 0)
                {
                    _ModbusState = true;
                    return true;
                }

                Console.WriteLine("ModbusTCPWrite:ReadBad");
                _ModbusState = false;
                return false;
            }
        }
    }

    public class SYModbusRTU: SY_Modbus
    {
        public SerialPort SYSerial;

        public string PortName = "COM1";

        public int BaudRate = 19200;

        public Parity Parity = Parity.Even;

        public int DataBits = 8;

        public StopBits StopBits = StopBits.One;

        public new int ReceiveTimeout = 1000;

        public new int SendTimeout = 1000;

        public new int Protocol_Timeout = 1000;

        public bool ReConnect = true;

        public bool Print = false;

        private object SerialLock = new object();

        private object SerialRecLock = new object();

        private string mConnectState = "Idle";

        private bool mModbusState = false;

        private bool HasStartConnect = false;

        private bool HasStartSerialCheck = false;

        private string _ConnectState
        {
            get
            {
                return mConnectState;
            }
            set
            {
                if (!(mConnectState != value))
                {
                    return;
                }

                mConnectState = value;
                if (ConnectStateChanged != null)
                {
                    ConnectStateChanged(null, mConnectState);
                }

                if (mConnectState == "Faulted")
                {
                    if (ReConnect)
                    {
                        StartConnect();
                    }
                }
                else if (mConnectState == "Connected")
                {
                    StartSerialCheck();
                }
            }
        }

        private bool _ModbusState
        {
            get
            {
                return mModbusState;
            }
            set
            {
                if (mModbusState != value)
                {
                    mModbusState = value;
                    if (ModbusStateChanged != null)
                    {
                        ModbusStateChanged(null, mModbusState);
                    }

                    if (mModbusState)
                    {
                    }
                }
            }
        }

        public string ConnectState => mConnectState;

        public bool ModbusState => mModbusState;

        public override event EventHandler<string> ConnectStateChanged;

        public override event EventHandler<bool> ModbusStateChanged;

        public SYModbusRTU(string _PortName, int _BaudRate = 19200, Parity _Parity = Parity.Even, int _DataBits = 8, StopBits _StopBits = StopBits.One, int _ReceiveTimeout = 1000, int _SendTimeout = 1000, bool _ReConnect = true, bool _Print = false)
        {
            PortName = _PortName;
            BaudRate = _BaudRate;
            Parity = _Parity;
            DataBits = _DataBits;
            StopBits = _StopBits;
            ReceiveTimeout = _ReceiveTimeout;
            SendTimeout = _SendTimeout;
            ReConnect = _ReConnect;
            Print = _Print;
        }

        public override async void StartConnect()
        {
            await Task.Delay(10);
            if (HasStartConnect)
            {
                return;
            }

            HasStartConnect = true;
            if (_ConnectState == "Idle" || _ConnectState == "Closed")
            {
                SYSerial = new SerialPort(PortName, BaudRate, Parity, DataBits, StopBits);
            }

            SYSerial.ReadTimeout = ReceiveTimeout;
            SYSerial.WriteTimeout = SendTimeout;
            int mTime = 100;
            bool TempConnected = false;
            while (_ConnectState != "Connected" && _ConnectState != "Closing" && HasStartConnect)
            {
                _ConnectState = "Connecting";
                Task Task_Connect = Task.Run(delegate
                {
                    try
                    {
                        SYSerial.Open();
                        TempConnected = true;
                        Console.WriteLine("端口打开成功！");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine("ReConnect:" + ex.Message + ",将在" + mTime + "ms后重试！");
                        Thread.Sleep(mTime);
                        mTime = ((mTime < 1000) ? (mTime + 50) : 1000);
                    }
                });
                await Task_Connect;
                if (TempConnected)
                {
                    _ConnectState = "Connected";
                }
            }

            HasStartConnect = false;
            if (_ConnectState == "Closing")
            {
                _ConnectState = "Closed";
            }
        }

        public override void Close()
        {
            try
            {
                _ConnectState = "Closing";
                SYSerial.Close();
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
            }
        }

        private async void StartSerialCheck()
        {
            if (HasStartSerialCheck)
            {
                return;
            }

            HasStartSerialCheck = true;
            while (SYSerial.IsOpen)
            {
                bool TempConnected = true;
                await Task.Delay(1000);
                Task TaskRec = Task.Run(delegate
                {
                    lock (SerialRecLock)
                    {
                        if (!SYSerial.IsOpen)
                        {
                            TempConnected = false;
                        }
                    }
                });
                await TaskRec;
                if (!TempConnected)
                {
                    if (_ConnectState != "Closing")
                    {
                        SYSerial.Close();
                        _ConnectState = "Faulted";
                        _ModbusState = false;
                    }
                    else
                    {
                        _ConnectState = "Closed";
                        _ModbusState = false;
                    }
                }
            }

            HasStartSerialCheck = false;
        }

        public override int[] ModbusRead(int mDevIndex, int mFunction, int mDevAdd, int mDataToRead = 1)
        {
            if (_ConnectState != "Connected")
            {
                _ModbusState = false;
                return null;
            }

            byte[] array = new byte[8]
            {
            Convert.ToByte(mDevIndex & 0xFF),
            Convert.ToByte(mFunction & 0xFF),
            Convert.ToByte((mDevAdd >> 8) & 0xFF),
            Convert.ToByte(mDevAdd & 0xFF),
            Convert.ToByte((mDataToRead >> 8) & 0xFF),
            Convert.ToByte(mDataToRead & 0xFF),
            0,
            0
            };
            int num = CRC_Verify(array, array.Length - 2);
            array[6] = Convert.ToByte(num & 0xFF);
            array[7] = Convert.ToByte((num >> 8) & 0xFF);
            int num2 = mDataToRead;
            if (mFunction == 1)
            {
                num2 = ((num2 % 8 == 0) ? (num2 / 8) : (num2 / 8 + 1));
                num2 += 5;
            }
            else
            {
                num2 = num2 * 2 + 5;
            }

            byte[] array2 = new byte[num2];
            lock (SerialLock)
            {
                SYSerial.ReadExisting();
                SYSerial.Write(array, 0, array.Length);
                int bytesToRead = SYSerial.BytesToRead;
                int num3 = 0;
                while (bytesToRead < num2)
                {
                    Thread.Sleep(1);
                    bytesToRead = SYSerial.BytesToRead;
                    num3++;
                    if (num3 > Protocol_Timeout && bytesToRead < num2)
                    {
                        SYSerial.ReadExisting();
                        Console.WriteLine("ModbusRTURead:没有回应!");
                        _ModbusState = false;
                        return null;
                    }
                }

                SYSerial.Read(array2, 0, num2);
            }

            if (array2[0] == mDevIndex && array2[1] == mFunction)
            {
                int[] array3 = new int[mDataToRead];
                for (int i = 0; i < mDataToRead; i++)
                {
                    if (mFunction == 1)
                    {
                        array3[i] = (array2[3 + i / 8] >> i % 8) & 1;
                    }
                    else
                    {
                        array3[i] = (array2[3 + i * 2] << 8) + array2[4 + i * 2];
                    }
                }

                _ModbusState = true;
                return array3;
            }

            Console.WriteLine("ModbusRTURead:ReadBad");
            _ModbusState = false;
            return null;
        }

        public override bool ModbusWrite(int mDevIndex, int mFunction, int mDevAdd, int[] mDataToWrite)
        {
            if (_ConnectState != "Connected")
            {
                _ModbusState = false;
                return false;
            }

            if (mDataToWrite == null)
            {
                return false;
            }

            int num = 0;
            num = ((mFunction != 15) ? (mDataToWrite.Length * 2) : ((mDataToWrite.Length % 8 == 0) ? (mDataToWrite.Length / 8) : (mDataToWrite.Length / 8 + 1)));
            byte[] array = new byte[9 + num];
            array[0] = Convert.ToByte(mDevIndex & 0xFF);
            array[1] = Convert.ToByte(mFunction & 0xFF);
            array[2] = Convert.ToByte((mDevAdd >> 8) & 0xFF);
            array[3] = Convert.ToByte(mDevAdd & 0xFF);
            array[4] = Convert.ToByte((mDataToWrite.Length >> 8) & 0xFF);
            array[5] = Convert.ToByte(mDataToWrite.Length & 0xFF);
            array[6] = Convert.ToByte(num & 0xFF);
            if (mFunction == 15)
            {
                for (int i = 0; i * 8 < mDataToWrite.Length; i++)
                {
                    string text = "";
                    for (int j = 0; j < 8; j++)
                    {
                        text = ((j + i * 8 >= mDataToWrite.Length) ? ("0" + text) : ((mDataToWrite[j + i * 8] != 0) ? ("1" + text) : ("0" + text)));
                    }

                    array[7 + i] = Convert.ToByte(text, 2);
                }
            }
            else
            {
                for (int k = 0; k < mDataToWrite.Length; k++)
                {
                    array[2 * k + 7] = Convert.ToByte((mDataToWrite[k] >> 8) & 0xFF);
                    array[2 * k + 8] = Convert.ToByte(mDataToWrite[k] & 0xFF);
                }
            }

            int num2 = CRC_Verify(array, array.Length - 2);
            array[array.Length - 2] = Convert.ToByte(num2 & 0xFF);
            array[array.Length - 1] = Convert.ToByte((num2 >> 8) & 0xFF);
            int num3 = 8;
            byte[] array2 = new byte[num3];
            lock (SerialLock)
            {
                SYSerial.ReadExisting();
                SYSerial.Write(array, 0, array.Length);
                int bytesToRead = SYSerial.BytesToRead;
                int num4 = 0;
                while (bytesToRead < num3)
                {
                    Thread.Sleep(1);
                    bytesToRead = SYSerial.BytesToRead;
                    num4++;
                    if (num4 > Protocol_Timeout && bytesToRead < num3)
                    {
                        SYSerial.ReadExisting();
                        Console.WriteLine("ModbusRTUWrite:没有回应!");
                        _ModbusState = false;
                        return false;
                    }
                }

                SYSerial.Read(array2, 0, num3);
            }

            if (array2[0] == array[0] && array2[1] == array[1] && array2[2] == array[2] && array2[3] == array[3] && array2[4] == array[4] && array2[5] == array[5])
            {
                _ModbusState = true;
                return true;
            }

            Console.WriteLine("ModbusRTUWrite:ReadBad");
            _ModbusState = false;
            return false;
        }

        private int CRC_Verify(byte[] _Bytes, int _BufLen)
        {
            int num = 65535;
            int num2 = 40961;
            for (int i = 0; i < _BufLen; i++)
            {
                num ^= _Bytes[i];
                for (int j = 0; j < 8; j++)
                {
                    num = (((num & 1) == 0) ? (num >> 1) : ((num >> 1) ^ num2));
                }
            }

            return num;
        }
    }
}
