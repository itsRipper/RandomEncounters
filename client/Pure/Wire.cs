using System.IO;
using System.Numerics;

namespace RandomEncounters.Pure;

// The bytes that travel between the machines of a co-op raid: version, number, kind, content.
public static class Wire {
    // Goes up with every change to a message, because machines with different versions must not guess.
    public const byte Version = 1;

    private enum Kind : byte {
        Hello, Welcome, Answered, ItemDropped, ItemRemoved, BodyLaid, CasingsScattered, Painted, Bloodied, Posed, StoodUp, HeadTurned, Behaved,
        LightOn, LightOff, PromptOn, PromptOff, SafeOpened,
    }

    public static byte VersionOf(byte[] message) => message.Length > 0 ? message[0] : (byte)0;

    public static byte[] Write(int number, Message message) {
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes);
        writer.Write(Version);
        writer.Write(number);
        switch (message) {
            case Hello hello:
                Begin(Kind.Hello);
                writer.Write(hello.Visit);
                break;
            case Welcome:
                Begin(Kind.Welcome);
                break;
            case Answered answer:
                Begin(Kind.Answered);
                writer.Write(answer.Prompt);
                writer.Write(answer.ProfileId);
                writer.Write(answer.ItemId);
                break;
            case ItemDropped drop:
                Begin(Kind.ItemDropped);
                writer.Write(drop.Id);
                Block(drop.Item);
                Place(drop.Position);
                writer.Write(drop.Yaw);
                break;
            case ItemRemoved removal:
                Begin(Kind.ItemRemoved);
                writer.Write(removal.Id);
                break;
            case BodyLaid body:
                Begin(Kind.BodyLaid);
                writer.Write(body.Id);
                Block(body.Profile);
                Place(body.Position);
                writer.Write(body.Facing);
                writer.Write(body.Clip);
                break;
            case CasingsScattered casings:
                Begin(Kind.CasingsScattered);
                writer.Write(casings.Ammo);
                writer.Write(casings.Count);
                Place(casings.Place);
                writer.Write(casings.Radius);
                writer.Write(casings.Seed);
                break;
            case Painted { Mark: var mark }:
                Begin(Kind.Painted);
                writer.Write((byte)mark.Kind);
                Place(mark.Position);
                Place(mark.Direction);
                writer.Write(mark.Count);
                writer.Write(mark.Spread);
                writer.Write(mark.Seed);
                break;
            case Bloodied blood:
                Begin(Kind.Bloodied);
                writer.Write(blood.ProfileId);
                break;
            case Posed pose:
                Begin(Kind.Posed);
                writer.Write(pose.ProfileId);
                writer.Write(pose.Clip);
                writer.Write(pose.Facing);
                writer.Write(pose.Seat.HasValue);
                if (pose.Seat is { } seat) Place(seat);
                writer.Write(pose.SeatHeight);
                break;
            case StoodUp end:
                Begin(Kind.StoodUp);
                writer.Write(end.ProfileId);
                break;
            case HeadTurned turn:
                Begin(Kind.HeadTurned);
                writer.Write(turn.ProfileId);
                writer.Write(turn.Yaw);
                break;
            case Behaved mood:
                Begin(Kind.Behaved);
                writer.Write(mood.ProfileId);
                writer.Write(mood.Relaxed);
                writer.Write(mood.Rummaging);
                break;
            case LightOn light:
                Begin(Kind.LightOn);
                writer.Write(light.Id);
                Place(light.Position);
                Place(light.Color);
                writer.Write(light.Range);
                writer.Write(light.Strength);
                break;
            case LightOff light:
                Begin(Kind.LightOff);
                writer.Write(light.Id);
                break;
            case PromptOn prompt:
                Begin(Kind.PromptOn);
                writer.Write(prompt.Id);
                Place(prompt.Position);
                writer.Write(prompt.Text);
                writer.Write((byte)prompt.Need);
                break;
            case PromptOff prompt:
                Begin(Kind.PromptOff);
                writer.Write(prompt.Id);
                break;
            case SafeOpened safe:
                Begin(Kind.SafeOpened);
                writer.Write(safe.Id);
                break;
            default: throw new ArgumentOutOfRangeException(nameof(message));
        }
        return bytes.ToArray();

        void Begin(Kind kind) => writer.Write((byte)kind);

        void Place(Vector3 place) {
            writer.Write(place.X);
            writer.Write(place.Y);
            writer.Write(place.Z);
        }

        void Block(byte[] block) {
            writer.Write(block.Length);
            writer.Write(block);
        }
    }

    // Throws InvalidDataException for everything that is not a whole message of this version.
    public static (int Number, Message Message) Read(byte[] message) {
        using var bytes = new MemoryStream(message);
        using var reader = new BinaryReader(bytes);
        try {
            if (reader.ReadByte() != Version) throw new InvalidDataException("another version");
            var number = reader.ReadInt32();
            var content = Content((Kind)reader.ReadByte());
            return bytes.Position == bytes.Length ? (number, content) : throw new InvalidDataException("more than one message");
        }
        catch (EndOfStreamException) { throw new InvalidDataException("cut off"); }

        Message Content(Kind kind) => kind switch {
            Kind.Hello => new Hello(reader.ReadInt32()),
            Kind.Welcome => new Welcome(),
            Kind.Answered => new Answered(reader.ReadInt32(), reader.ReadString(), reader.ReadString()),
            Kind.ItemDropped => new ItemDropped(reader.ReadString(), Block(), Place(), reader.ReadSingle()),
            Kind.ItemRemoved => new ItemRemoved(reader.ReadString()),
            Kind.BodyLaid => new BodyLaid(reader.ReadString(), Block(), Place(), reader.ReadSingle(), reader.ReadString()),
            Kind.CasingsScattered => new CasingsScattered(reader.ReadString(), reader.ReadInt32(), Place(), reader.ReadSingle(), reader.ReadInt32()),
            Kind.Painted => new Painted(new Mark((MarkKind)reader.ReadByte(), Place(), Place(), reader.ReadInt32(), reader.ReadSingle(), reader.ReadInt32())),
            Kind.Bloodied => new Bloodied(reader.ReadString()),
            Kind.Posed => new Posed(reader.ReadString(), reader.ReadString(), reader.ReadSingle(), reader.ReadBoolean() ? Place() : null, reader.ReadSingle()),
            Kind.StoodUp => new StoodUp(reader.ReadString()),
            Kind.HeadTurned => new HeadTurned(reader.ReadString(), reader.ReadSingle()),
            Kind.Behaved => new Behaved(reader.ReadString(), reader.ReadBoolean(), reader.ReadBoolean()),
            Kind.LightOn => new LightOn(reader.ReadInt32(), Place(), Place(), reader.ReadSingle(), reader.ReadSingle()),
            Kind.LightOff => new LightOff(reader.ReadInt32()),
            Kind.PromptOn => new PromptOn(reader.ReadInt32(), Place(), reader.ReadString(), (Need)reader.ReadByte()),
            Kind.PromptOff => new PromptOff(reader.ReadInt32()),
            Kind.SafeOpened => new SafeOpened(reader.ReadString()),
            _ => throw new InvalidDataException($"unknown kind {kind}"),
        };

        Vector3 Place() => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

        byte[] Block() {
            var length = reader.ReadInt32();
            if (length < 0 || length > bytes.Length - bytes.Position) throw new InvalidDataException("cut off");
            return reader.ReadBytes(length);
        }
    }
}
