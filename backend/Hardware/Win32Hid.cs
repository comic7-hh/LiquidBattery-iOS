using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Channels;
using Microsoft.Win32.SafeHandles;

namespace LiquidBattery.Hardware;

public sealed record ConnectedBluetoothDevice(
    string Mac,
    string Name,
    string InstanceId,
    bool IsBle);

public sealed record HidEndpointInfo(
    string Path,
    ushort VendorId,
    ushort ProductId,
    ushort VersionNumber,
    ushort UsagePage,
    ushort Usage,
    int InputLength,
    int OutputLength,
    int FeatureLength,
    string Manufacturer,
    string Product);

public sealed class HidChannel : IDisposable
{
    private readonly SafeFileHandle _handle;
    private readonly FileStream _stream;
    private readonly int _inputLength;
    private readonly int _outputLength;
    private readonly CancellationTokenSource _cts = new();
    private readonly Channel<byte[]> _rxChannel = Channel.CreateBounded<byte[]>(new BoundedChannelOptions(64)
    {
        FullMode = BoundedChannelFullMode.DropOldest
    });
    private readonly Task _readerTask;
    private bool _disposed;

    private HidChannel(SafeFileHandle handle, int inputLength, int outputLength)
    {
        _handle = handle;
        _inputLength = inputLength;
        _outputLength = outputLength;
        // CRITICAL: bufferSize = 0 disables BufferedFileStreamStrategy lock, allowing concurrent ReadAsync + WriteAsync without deadlocking!
        _stream = new FileStream(_handle, FileAccess.ReadWrite, bufferSize: 0, isAsync: true);
        _readerTask = Task.Run(ReadLoopAsync);
    }

    public static HidChannel? Open(HidEndpointInfo endpoint)
    {
        var handle = Win32Hid.CreateFile(
            endpoint.Path,
            Win32Hid.GENERIC_READ | Win32Hid.GENERIC_WRITE,
            Win32Hid.FILE_SHARE_READ | Win32Hid.FILE_SHARE_WRITE,
            IntPtr.Zero,
            Win32Hid.OPEN_EXISTING,
            Win32Hid.FILE_FLAG_OVERLAPPED,
            IntPtr.Zero);

        if (handle.IsInvalid)
        {
            handle.Dispose();
            return null;
        }

        try
        {
            return new HidChannel(handle, endpoint.InputLength, endpoint.OutputLength);
        }
        catch
        {
            handle.Dispose();
            return null;
        }
    }

    private async Task ReadLoopAsync()
    {
        if (_inputLength <= 0) return;
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                var buf = new byte[_inputLength];
                var read = await _stream.ReadAsync(buf.AsMemory(0, _inputLength), _cts.Token);
                if (read > 0)
                {
                    _rxChannel.Writer.TryWrite(buf);
                }
            }
        }
        catch
        {
            // Closed or cancelled
        }
    }

    public void DrainInput()
    {
        while (_rxChannel.Reader.TryRead(out _)) { }
    }

    public async Task<byte[]?> ExchangeAsync(
        byte[] request,
        Func<byte[], bool> matcher,
        int timeoutMs = 450,
        CancellationToken ct = default)
    {
        if (_disposed || _outputLength <= 0) return null;

        byte[] payload = request;
        if (request.Length != _outputLength)
        {
            payload = new byte[_outputLength];
            Array.Copy(request, payload, Math.Min(request.Length, _outputLength));
        }

        DrainInput();

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct, _cts.Token);
        timeoutCts.CancelAfter(timeoutMs);

        try
        {
            await _stream.WriteAsync(payload.AsMemory(0, payload.Length), timeoutCts.Token);
        }
        catch
        {
            return null;
        }

        try
        {
            while (await _rxChannel.Reader.WaitToReadAsync(timeoutCts.Token))
            {
                while (_rxChannel.Reader.TryRead(out var packet))
                {
                    if (matcher(packet))
                    {
                        return packet;
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
        }

        return null;
    }

    public async Task<byte[]?> WaitPacketAsync(Func<byte[], bool> matcher, int timeoutMs = 350, CancellationToken ct = default)
    {
        if (_disposed || _inputLength <= 0) return null;
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct, _cts.Token);
        timeoutCts.CancelAfter(timeoutMs);
        try
        {
            while (await _rxChannel.Reader.WaitToReadAsync(timeoutCts.Token))
            {
                while (_rxChannel.Reader.TryRead(out var packet))
                {
                    if (matcher(packet)) return packet;
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        return null;
    }

    public bool TrySetFeature(byte[] report) => Win32Hid.HidD_SetFeature(_handle, report, report.Length);
    public bool TryGetFeature(byte[] buffer) => Win32Hid.HidD_GetFeature(_handle, buffer, buffer.Length);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _cts.Cancel(); } catch { }
        try { Win32Hid.CancelIoEx(_handle, IntPtr.Zero); } catch { }
        try { _stream.Dispose(); } catch { }
        try { _handle.Dispose(); } catch { }
        _cts.Dispose();
    }
}

public static class Win32Hid
{
    public const uint GENERIC_READ = 0x80000000;
    public const uint GENERIC_WRITE = 0x40000000;
    public const uint FILE_SHARE_READ = 0x00000001;
    public const uint FILE_SHARE_WRITE = 0x00000002;
    public const uint OPEN_EXISTING = 3;
    public const uint FILE_FLAG_OVERLAPPED = 0x40000000;

    private const uint DIGCF_PRESENT = 0x00000002;
    private const uint DIGCF_DEVICEINTERFACE = 0x00000010;
    private const uint DIGCF_ALLCLASSES = 0x00000004;

    [StructLayout(LayoutKind.Sequential)]
    public struct SP_DEVICE_INTERFACE_DATA
    {
        public int cbSize;
        public Guid InterfaceClassGuid;
        public int Flags;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SP_DEVINFO_DATA
    {
        public uint cbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DEVPROPKEY
    {
        public Guid fmtid;
        public uint pid;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct HIDD_ATTRIBUTES
    {
        public int Size;
        public ushort VendorID;
        public ushort ProductID;
        public ushort VersionNumber;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct HIDP_CAPS
    {
        public ushort Usage;
        public ushort UsagePage;
        public ushort InputReportByteLength;
        public ushort OutputReportByteLength;
        public ushort FeatureReportByteLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
        public ushort[] Reserved;
        public ushort NumberLinkCollectionNodes;
        public ushort NumberInputButtonCaps;
        public ushort NumberInputValueCaps;
        public ushort NumberInputDataIndices;
        public ushort NumberOutputButtonCaps;
        public ushort NumberOutputValueCaps;
        public ushort NumberOutputDataIndices;
        public ushort NumberFeatureButtonCaps;
        public ushort NumberFeatureValueCaps;
        public ushort NumberFeatureDataIndices;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct XINPUT_BATTERY_INFORMATION
    {
        public byte BatteryType;
        public byte BatteryLevel;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct XINPUT_STATE
    {
        public uint dwPacketNumber;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 12)]
        public byte[] Gamepad;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DEV_BROADCAST_DEVICEINTERFACE
    {
        public int dbcc_size;
        public int dbcc_devicetype;
        public int dbcc_reserved;
        public Guid dbcc_classguid;
        public short dbcc_name;
    }

    public const int DBT_DEVTYP_DEVICEINTERFACE = 0x00000005;
    public const int DEVICE_NOTIFY_WINDOW_HANDLE = 0x00000000;

    // USB device, HID, Bluetooth Radio & Bluetooth LE interface GUIDs for live discovery
    public static readonly Guid GUID_DEVINTERFACE_USB_DEVICE = new("A5DCBF10-6530-11D2-901F-00C04FB951ED");
    public static readonly Guid GUID_DEVINTERFACE_HID = new("4D1E55B2-F16F-11CF-88CB-001111000030");
    public static readonly Guid GUID_BTHPORT_DEVICE_INTERFACE = new("0850302A-B344-4FDA-9BE9-90576B8D46F0");
    public static readonly Guid GUID_BLUETOOTHLE_DEVICE_INTERFACE = new("781AEE18-7733-4CE4-ADD0-91F41C67B592");

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr RegisterDeviceNotification(IntPtr hRecipient, IntPtr notificationFilter, int flags);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UnregisterDeviceNotification(IntPtr handle);

    [DllImport("hid.dll")]
    public static extern void HidD_GetHidGuid(out Guid hidGuid);

    [DllImport("hid.dll")]
    public static extern bool HidD_GetAttributes(SafeFileHandle handle, ref HIDD_ATTRIBUTES attributes);

    [DllImport("hid.dll")]
    public static extern bool HidD_GetPreparsedData(SafeFileHandle handle, out IntPtr preparsedData);

    [DllImport("hid.dll")]
    public static extern bool HidD_FreePreparsedData(IntPtr preparsedData);

    [DllImport("hid.dll")]
    public static extern int HidP_GetCaps(IntPtr preparsedData, out HIDP_CAPS capabilities);

    [DllImport("hid.dll", CharSet = CharSet.Unicode)]
    public static extern bool HidD_GetProductString(SafeFileHandle handle, StringBuilder buffer, int bufferLength);

    [DllImport("hid.dll", CharSet = CharSet.Unicode)]
    public static extern bool HidD_GetManufacturerString(SafeFileHandle handle, StringBuilder buffer, int bufferLength);

    [DllImport("hid.dll", SetLastError = true)]
    public static extern bool HidD_SetFeature(SafeFileHandle handle, byte[] reportBuffer, int reportBufferLength);

    [DllImport("hid.dll", SetLastError = true)]
    public static extern bool HidD_GetFeature(SafeFileHandle handle, byte[] reportBuffer, int reportBufferLength);

    [DllImport("setupapi.dll", SetLastError = true)]
    public static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr hwndParent, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    public static extern IntPtr SetupDiGetClassDevs(IntPtr classGuid, IntPtr enumerator, IntPtr hwndParent, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    public static extern bool SetupDiEnumDeviceInterfaces(
        IntPtr deviceInfoSet, IntPtr deviceInfoData, ref Guid interfaceClassGuid, uint memberIndex, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData);

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)]
    public static extern bool SetupDiGetDeviceInterfaceDetail(
        IntPtr deviceInfoSet, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData, IntPtr detailData, uint detailDataSize, out uint requiredSize, IntPtr deviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true)]
    public static extern bool SetupDiEnumDeviceInfo(IntPtr deviceInfoSet, uint memberIndex, ref SP_DEVINFO_DATA deviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern bool SetupDiGetDeviceProperty(
        IntPtr deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData, ref DEVPROPKEY propertyKey,
        out uint propertyType, byte[]? propertyBuffer, uint propertyBufferSize, out uint requiredSize, uint flags);

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern bool SetupDiGetDeviceInstanceId(
        IntPtr deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData, StringBuilder deviceInstanceId, uint size, out uint requiredSize);

    [DllImport("setupapi.dll")]
    public static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern SafeFileHandle CreateFile(
        string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes,
        uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool CancelIoEx(SafeFileHandle hFile, IntPtr lpOverlapped);

    [DllImport("kernel32.dll")]
    public static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);

    [DllImport("xinput1_4.dll")]
    public static extern uint XInputGetState(uint dwUserIndex, out XINPUT_STATE pState);

    [DllImport("xinput1_4.dll")]
    public static extern uint XInputGetBatteryInformation(uint dwUserIndex, byte devType, out XINPUT_BATTERY_INFORMATION pBatteryInfo);

    // DEVPKEY_Device_BatteryPlusCharging {104EA319-6EE2-4701-BD47-8DDBF425BBE5}, 2
    public static readonly DEVPROPKEY DEVPKEY_Device_BatteryPlusCharging = new()
    {
        fmtid = new Guid("104EA319-6EE2-4701-BD47-8DDBF425BBE5"),
        pid = 2
    };

    // DEVPKEY_Device_BatteryPlusChargingText / FriendlyName / DeviceDesc
    public static readonly DEVPROPKEY DEVPKEY_NAME = new()
    {
        fmtid = new Guid("B725F130-47EF-101A-A5F1-02608C9EEBAC"),
        pid = 10
    };

    public static readonly DEVPROPKEY DEVPKEY_Device_FriendlyName = new()
    {
        fmtid = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),
        pid = 14
    };

    // DEVPKEY_Device_IsConnected {83DA6326-97A6-4088-9453-A1923F573B29}, 15
    public static readonly DEVPROPKEY DEVPKEY_Device_IsConnected = new()
    {
        fmtid = new Guid("83DA6326-97A6-4088-9453-A1923F573B29"),
        pid = 15
    };

    public static List<HidEndpointInfo> EnumerateHidEndpoints()
    {
        var results = new List<HidEndpointInfo>();
        HidD_GetHidGuid(out var hidGuid);
        var devSet = SetupDiGetClassDevs(ref hidGuid, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
        if (devSet == IntPtr.Zero || devSet == new IntPtr(-1))
        {
            return results;
        }

        try
        {
            var ifData = new SP_DEVICE_INTERFACE_DATA
            {
                cbSize = Marshal.SizeOf<SP_DEVICE_INTERFACE_DATA>()
            };

            for (uint i = 0; SetupDiEnumDeviceInterfaces(devSet, IntPtr.Zero, ref hidGuid, i, ref ifData); i++)
            {
                SetupDiGetDeviceInterfaceDetail(devSet, ref ifData, IntPtr.Zero, 0, out var requiredSize, IntPtr.Zero);
                if (requiredSize == 0) continue;

                var detailBuf = Marshal.AllocHGlobal((int)requiredSize);
                try
                {
                    Marshal.WriteInt32(detailBuf, IntPtr.Size == 8 ? 8 : 6);
                    if (!SetupDiGetDeviceInterfaceDetail(devSet, ref ifData, detailBuf, requiredSize, out _, IntPtr.Zero))
                        continue;

                    var path = Marshal.PtrToStringAuto(detailBuf + 4);
                    if (string.IsNullOrEmpty(path)) continue;

                    using var handle = CreateFile(path, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                    if (handle.IsInvalid) continue;

                    var attr = new HIDD_ATTRIBUTES { Size = Marshal.SizeOf<HIDD_ATTRIBUTES>() };
                    if (!HidD_GetAttributes(handle, ref attr)) continue;

                    ushort usagePage = 0, usage = 0;
                    int inLen = 0, outLen = 0, featLen = 0;
                    if (HidD_GetPreparsedData(handle, out var preparsed))
                    {
                        try
                        {
                            if (HidP_GetCaps(preparsed, out var caps) > 0)
                            {
                                usagePage = caps.UsagePage;
                                usage = caps.Usage;
                                inLen = caps.InputReportByteLength;
                                outLen = caps.OutputReportByteLength;
                                featLen = caps.FeatureReportByteLength;
                            }
                        }
                        finally
                        {
                            HidD_FreePreparsedData(preparsed);
                        }
                    }

                    var mfg = new StringBuilder(256);
                    var prod = new StringBuilder(256);
                    HidD_GetManufacturerString(handle, mfg, mfg.Capacity * 2);
                    HidD_GetProductString(handle, prod, prod.Capacity * 2);

                    results.Add(new HidEndpointInfo(
                        path,
                        attr.VendorID,
                        attr.ProductID,
                        attr.VersionNumber,
                        usagePage,
                        usage,
                        inLen,
                        outLen,
                        featLen,
                        mfg.ToString().Trim(),
                        prod.ToString().Trim()));
                }
                finally
                {
                    Marshal.FreeHGlobal(detailBuf);
                }
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(devSet);
        }

        return results;
    }

    public static List<(string InstanceId, string Name, byte BatteryLevel)> EnumeratePnpBatteryDevices()
    {
        var results = new List<(string, string, byte)>();
        var devSet = SetupDiGetClassDevs(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
        if (devSet == IntPtr.Zero || devSet == new IntPtr(-1)) return results;

        try
        {
            var devInfo = new SP_DEVINFO_DATA { cbSize = (uint)Marshal.SizeOf<SP_DEVINFO_DATA>() };
            var batKey = DEVPKEY_Device_BatteryPlusCharging;
            var connKey = DEVPKEY_Device_IsConnected;
            var nameKey = DEVPKEY_NAME;
            var friendlyKey = DEVPKEY_Device_FriendlyName;

            var batBuf = new byte[4];
            var boolBuf = new byte[4];
            var strBuf = new byte[512];
            var idBuf = new StringBuilder(512);

            // Pass 1: Collect currently connected Bluetooth MAC addresses (12 hex chars) and their clean master names
            // from BTHENUM\DEV_<MAC> and BTHLE\DEV_<MAC>, plus raw battery-bearing nodes.
            var connectedBtMacs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var rawBatteryNodes = new List<(string InstanceId, string Name, byte Battery, bool? DirectConnected, string? BtMac)>();

            for (uint i = 0; SetupDiEnumDeviceInfo(devSet, i, ref devInfo); i++)
            {
                idBuf.Clear();
                if (!SetupDiGetDeviceInstanceId(devSet, ref devInfo, idBuf, (uint)idBuf.Capacity, out _))
                    continue;

                string instanceId = idBuf.ToString();
                string? mac = ExtractBluetoothMac(instanceId);

                bool? isConn = null;
                if (SetupDiGetDeviceProperty(devSet, ref devInfo, ref connKey, out _, boolBuf, (uint)boolBuf.Length, out var cReq, 0) && cReq >= 1)
                {
                    isConn = boolBuf[0] != 0;
                }

                // Master Bluetooth device node: BTHENUM\DEV_<MAC>\... or BTHLE\DEV_<MAC>\...
                if (mac != null && isConn == true &&
                    (instanceId.StartsWith("BTHENUM\\DEV_", StringComparison.OrdinalIgnoreCase) ||
                     instanceId.StartsWith("BTHLE\\DEV_", StringComparison.OrdinalIgnoreCase)))
                {
                    string masterName = ReadDeviceName(devSet, ref devInfo, ref friendlyKey, ref nameKey, strBuf);
                    if (!string.IsNullOrWhiteSpace(masterName))
                    {
                        connectedBtMacs[mac] = masterName;
                    }
                }

                // Battery property check (covers BLE GATT 0x180F + Classic Bluetooth HFP Hands-Free AG {0000111E-...})
                if (SetupDiGetDeviceProperty(devSet, ref devInfo, ref batKey, out _, batBuf, (uint)batBuf.Length, out var req, 0) && req >= 1)
                {
                    byte battery = batBuf[0];
                    if (battery <= 100)
                    {
                        string nodeName = ReadDeviceName(devSet, ref devInfo, ref friendlyKey, ref nameKey, strBuf);
                        rawBatteryNodes.Add((instanceId, nodeName, battery, isConn, mac));
                    }
                }
            }

            // Pass 2: Filter out disconnected paired Bluetooth devices that retain stale HFP/BLE battery values
            foreach (var node in rawBatteryNodes)
            {
                if (node.BtMac != null)
                {
                    // Must either be in connectedBtMacs or explicitly report IsConnected == true
                    if (!connectedBtMacs.TryGetValue(node.BtMac, out var masterName) && node.DirectConnected != true)
                    {
                        continue;
                    }

                    string bestName = !string.IsNullOrWhiteSpace(masterName) ? masterName : node.Name;
                    results.Add((node.InstanceId, bestName, node.Battery));
                }
                else
                {
                    if (node.DirectConnected == false) continue;
                    results.Add((node.InstanceId, node.Name, node.Battery));
                }
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(devSet);
        }

        return results;
    }

    public static IntPtr RegisterInterfaceNotification(IntPtr hwnd, Guid interfaceGuid)
    {
        var filter = new DEV_BROADCAST_DEVICEINTERFACE
        {
            dbcc_size = Marshal.SizeOf<DEV_BROADCAST_DEVICEINTERFACE>(),
            dbcc_devicetype = DBT_DEVTYP_DEVICEINTERFACE,
            dbcc_reserved = 0,
            dbcc_classguid = interfaceGuid,
            dbcc_name = 0
        };
        IntPtr buffer = Marshal.AllocHGlobal(filter.dbcc_size);
        try
        {
            Marshal.StructureToPtr(filter, buffer, false);
            return RegisterDeviceNotification(hwnd, buffer, DEVICE_NOTIFY_WINDOW_HANDLE);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    public static List<ConnectedBluetoothDevice> EnumerateConnectedBluetoothDevices()
    {
        var results = new List<ConnectedBluetoothDevice>();
        var seenMacs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var devSet = SetupDiGetClassDevs(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
        if (devSet == IntPtr.Zero || devSet == new IntPtr(-1)) return results;

        try
        {
            var devInfo = new SP_DEVINFO_DATA { cbSize = (uint)Marshal.SizeOf<SP_DEVINFO_DATA>() };
            var connKey = DEVPKEY_Device_IsConnected;
            var nameKey = DEVPKEY_NAME;
            var friendlyKey = DEVPKEY_Device_FriendlyName;

            var boolBuf = new byte[4];
            var strBuf = new byte[512];
            var idBuf = new StringBuilder(512);

            for (uint i = 0; SetupDiEnumDeviceInfo(devSet, i, ref devInfo); i++)
            {
                idBuf.Clear();
                if (!SetupDiGetDeviceInstanceId(devSet, ref devInfo, idBuf, (uint)idBuf.Capacity, out _))
                    continue;

                string instanceId = idBuf.ToString();
                bool isClassic = instanceId.StartsWith("BTHENUM\\DEV_", StringComparison.OrdinalIgnoreCase);
                bool isBle = instanceId.StartsWith("BTHLE\\DEV_", StringComparison.OrdinalIgnoreCase);
                if (!isClassic && !isBle) continue;

                string? mac = ExtractBluetoothMac(instanceId);
                if (string.IsNullOrEmpty(mac) || !seenMacs.Add(mac)) continue;

                if (SetupDiGetDeviceProperty(devSet, ref devInfo, ref connKey, out _, boolBuf, (uint)boolBuf.Length, out var cReq, 0) &&
                    cReq >= 1 && boolBuf[0] != 0)
                {
                    string name = ReadDeviceName(devSet, ref devInfo, ref friendlyKey, ref nameKey, strBuf);
                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        results.Add(new ConnectedBluetoothDevice(mac, name.Trim(), instanceId, isBle));
                    }
                }
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(devSet);
        }

        return results;
    }

    private static string ReadDeviceName(
        IntPtr devSet,
        ref SP_DEVINFO_DATA devInfo,
        ref DEVPROPKEY friendlyKey,
        ref DEVPROPKEY nameKey,
        byte[] strBuf)
    {
        if (SetupDiGetDeviceProperty(devSet, ref devInfo, ref friendlyKey, out _, strBuf, (uint)strBuf.Length, out var fnReq, 0) && fnReq >= 2)
        {
            var s = Encoding.Unicode.GetString(strBuf, 0, (int)fnReq).TrimEnd('\0');
            if (!string.IsNullOrWhiteSpace(s)) return s;
        }
        if (SetupDiGetDeviceProperty(devSet, ref devInfo, ref nameKey, out _, strBuf, (uint)strBuf.Length, out var nReq, 0) && nReq >= 2)
        {
            var s = Encoding.Unicode.GetString(strBuf, 0, (int)nReq).TrimEnd('\0');
            if (!string.IsNullOrWhiteSpace(s)) return s;
        }
        return "蓝牙无线设备";
    }

    private static string? ExtractBluetoothMac(string instanceId)
    {
        if (!instanceId.StartsWith("BTH", StringComparison.OrdinalIgnoreCase))
            return null;

        // Patterns:
        // 1) BTHENUM\DEV_8892CCFF96C1\...
        // 2) BTHLE\DEV_CE69DFADCF4E\...
        // 3) BTHENUM\{0000111E-...}_LOCALMFG&0002\7&26335934&2&8892CCFF96C1_C00000000
        // 4) BTHLEDEVICE\{0000180F-...}_DEV_VID&..._CE69DFADCF4E\...
        int devIdx = instanceId.IndexOf("DEV_", StringComparison.OrdinalIgnoreCase);
        if (devIdx >= 0 && devIdx + 16 <= instanceId.Length)
        {
            string candidate = instanceId.Substring(devIdx + 4, 12);
            if (IsHex12(candidate)) return candidate.ToUpperInvariant();
        }

        // Scan 12-char hex tokens separated by '_', '&', or '\'
        var parts = instanceId.Split(new[] { '\\', '_', '&' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = parts.Length - 1; i >= 0; i--)
        {
            if (parts[i].Length == 12 && IsHex12(parts[i]) && !parts[i].Equals("000000000000", StringComparison.Ordinal))
            {
                return parts[i].ToUpperInvariant();
            }
        }

        return null;
    }

    private static bool IsHex12(string s)
    {
        if (s.Length != 12) return false;
        foreach (char c in s)
        {
            bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
            if (!hex) return false;
        }
        return true;
    }
}
