using System;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

internal static class NetworkLabel {
    // The network profile supplies the taskbar label. Leave the TUN interface itself alone.
    const string TunName="Karing TUN Network Adapter";
    [ComImport,Guid("DCB00005-570F-4A9B-8D69-199FDBA5723B"),InterfaceType(ComInterfaceType.InterfaceIsDual)]
    interface IConnection {
        void GetNetwork();
        void GetIsConnectedToInternet();
        void GetIsConnected();
        void GetConnectivity();
        void GetConnectionId();
        Guid GetAdapterId();
    }
    internal static bool Apply(bool rename){
        foreach(var adapter in NetworkInterface.GetAllNetworkInterfaces()){
            if(adapter.Name!=TunName || adapter.Description!=TunName+" Tunnel" || adapter.OperationalStatus!=OperationalStatus.Up)continue;
            Guid id=new Guid(adapter.Id);
            dynamic manager=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B")));
            foreach(dynamic network in manager.GetNetworks(1)){
                if(network.GetName()!=TunName)continue;
                int count=0;
                foreach(object connection in network.GetNetworkConnections()){
                    if(((IConnection)connection).GetAdapterId()!=id)return false;
                    count++;
                }
                if(count!=1)return false;
                if(rename)network.SetName("UserGuard VPN");
                return true;
            }
        }
        return false;
    }
}
