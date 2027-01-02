using BepInEx.Logging;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using Fika.Core.Main.GameMode;
using Fika.Core.Main.Utils;
using Fika.Core.Modding;
using Fika.Core.Modding.Events;
using Fika.Core.Networking;
using Fika.Core.Networking.LiteNetLib;
using Fika.Core.Networking.LiteNetLib.Utils;
using RandomEncounters.Coop;

namespace RandomEncounters.Fika;

// Never Fika's broadcast: somebody without this mod cannot read the packet and loses whatever arrives together with it.
public sealed class FikaLink : IFikaLink {
    private readonly ManualLogSource _log;
    private IFikaNetworkManager? _network;
    private bool _failing;

    public FikaLink(ManualLogSource log) {
        _log = log;
        FikaEventDispatcher.SubscribeEvent<FikaNetworkManagerCreatedEvent>(created => Connect(created.Manager));
        FikaEventDispatcher.SubscribeEvent<FikaNetworkManagerDestroyedEvent>(_ => _network = null);
        FikaEventDispatcher.SubscribeEvent<PeerDisconnectedEvent>(left => GuestLeft?.Invoke(left.Peer.Id));
    }

    public bool IsHost => !FikaBackendUtils.IsClient;
    public bool IsHeadless => FikaBackendUtils.IsHeadless;
    public int Guests => _network is FikaServer server ? server.NetServer.ConnectedPeersCount : 0;
    public string EntryPoint => Singleton<IFikaGame>.Instance.GameController.InfiltrationPoint;
    public Action<int, byte[]>? Received { private get; set; }
    public Action<int>? GuestLeft { private get; set; }

    public void CollectPlayers(List<Player> players) {
        if (_network?.CoopHandler is not { } coop || coop == null) return;
        foreach (var player in coop.HumanPlayers) players.Add(player);
    }

    public bool SendToHost(byte[] message) => Send(message, (network, packet) => network.SendData(ref packet, DeliveryMethod.ReliableOrdered));

    public bool SendToGuest(int guest, byte[] message) => Send(message, (network, packet) => {
        if (network.GetPeerById(guest) is { } peer) network.SendDataToPeer(ref packet, DeliveryMethod.ReliableOrdered, peer);
    });

    public byte[] Pack(Item item) {
        var writer = new NetDataWriter();
        writer.PutItem(item);
        return writer.CopyData();
    }

    public byte[] Pack(Profile profile) {
        var writer = new NetDataWriter();
        writer.PutProfile(profile);
        return writer.CopyData();
    }

    public Item UnpackItem(byte[] data) => new NetDataReader(data).GetItem();

    public Profile UnpackProfile(byte[] data) => new NetDataReader(data).GetProfile();

    private void Connect(IFikaNetworkManager network) {
        try {
            network.RegisterPacket<CuePacket, NetPeer>(Receive);
            _network = network;
            _failing = false;
        }
        catch (Exception exception) { _log.LogError($"RE_NO_LINK the encounters cannot be shown to the other players: {exception}"); }
    }

    private void Receive(CuePacket packet, NetPeer peer) {
        try { Received?.Invoke(peer.Id, packet.Content); }
        catch (Exception exception) { Report(exception); }
    }

    private bool Send(byte[] message, Action<IFikaNetworkManager, CuePacket> send) {
        if (_network == null) return false;
        try {
            send(_network, new CuePacket { Content = message });
            _failing = false;
            return true;
        }
        catch (Exception exception) {
            Report(exception);
            return false;
        }
    }

    // Sending is tried again in the next frame, so a lasting error is written once.
    private void Report(Exception exception) {
        if (!_failing) _log.LogError($"RE_LINK_FAILED {exception}");
        _failing = true;
    }
}
