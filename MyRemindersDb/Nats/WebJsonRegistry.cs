using System.Text.Json;
using NATS.Client.Core;
using NATS.Client.Serializers.Json;

namespace MyRemindersDb.Nats;

public class WebJsonRegistry : INatsSerializerRegistry
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public INatsSerialize<T> GetSerializer<T>() =>
        NatsDefaultSerializer<T>.Default.CombineWith(new NatsJsonSerializer<T>(Web));

    public INatsDeserialize<T> GetDeserializer<T>() =>
        NatsDefaultSerializer<T>.Default.CombineWith(new NatsJsonSerializer<T>(Web));
}