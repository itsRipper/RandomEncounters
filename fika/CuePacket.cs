using Fika.Core.Networking.LiteNetLib.Utils;

namespace RandomEncounters.Fika;

// One message of the mod. What is in it is decided by RandomEncounters.dll.
public struct CuePacket : INetSerializable {
    public byte[] Content;

    public void Serialize(NetDataWriter writer) {
        writer.Put(Content.Length);
        writer.Put(Content);
    }

    // Fika reads several packets in a row, so this one must never throw.
    public void Deserialize(NetDataReader reader) {
        Content = [];
        if (!reader.TryGetInt(out var length) || length <= 0 || length > reader.AvailableBytes) return;
        Content = new byte[length];
        reader.GetBytes(Content, length);
    }
}
