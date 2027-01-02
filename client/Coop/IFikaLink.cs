using EFT;
using EFT.InventoryLogic;

namespace RandomEncounters.Coop;

// Implemented by RandomEncounters.Fika.dll, which is loaded only together with Fika.
public interface IFikaLink {
    bool IsHost { get; }
    bool IsHeadless { get; }
    int Guests { get; }
    string EntryPoint { get; }
    Action<int, byte[]>? Received { set; }
    Action<int>? GuestLeft { set; }

    void CollectPlayers(List<Player> players);
    bool SendToHost(byte[] message);
    bool SendToGuest(int guest, byte[] message);
    byte[] Pack(Item item);
    byte[] Pack(Profile profile);
    Item UnpackItem(byte[] data);
    Profile UnpackProfile(byte[] data);
}
