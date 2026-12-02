using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using LastTrain.Motion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LastTrain.Tests
{
    /// <summary>FutuRiftPlatform на настоящем SDK: пакеты уходят по UDP, знаки углов верные, при выключении — нейтраль.</summary>
    public sealed class FutuRiftPlatformTests
    {
        UdpClient _listener;
        int _port;
        GameObject _go;

        [SetUp]
        public void SetUp()
        {
            _listener = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            _port = ((IPEndPoint)_listener.Client.LocalEndPoint).Port;
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null)
                UnityEngine.Object.Destroy(_go);
            _listener.Close();
        }

        /// <summary>Читает все пришедшие пакеты и возвращает последние pitch/roll (с учётом экранирования SDK).</summary>
        (int count, float pitch, float roll) Drain()
        {
            var count = 0;
            float pitch = float.NaN, roll = float.NaN;
            var from = new IPEndPoint(IPAddress.Any, 0);
            while (_listener.Available > 0)
            {
                var data = _listener.Receive(ref from);
                var raw = new List<byte>();
                for (var i = 4; i < data.Length - 1; i++)
                {
                    if (data[i] == 253)
                        raw.Add((byte)(data[++i] + 253));
                    else
                        raw.Add(data[i]);
                }
                pitch = BitConverter.ToSingle(raw.ToArray(), 0);
                roll = BitConverter.ToSingle(raw.ToArray(), 4);
                count++;
            }
            return (count, pitch, roll);
        }

        static IEnumerator Wait(float seconds)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
                yield return null;
        }

        [UnityTest]
        public IEnumerator SendsAngles_WithCalibratedAxes_AndEndsNeutral()
        {
            var settings = ScriptableObject.CreateInstance<FutuRiftSettings>();
            settings.ip = "127.0.0.1";
            settings.port = _port;
            settings.sendIntervalMs = 30;
            _go = new GameObject("FutuRift Test");
            _go.SetActive(false);
            var platform = _go.AddComponent<FutuRiftPlatform>();
            platform.Configure(settings);
            _go.SetActive(true);
            UnityEngine.Object.Destroy(settings);

            Assert.That(platform.IsConnected, Is.True);
            platform.SendAngles(4f, 2f);
            yield return Wait(0.3f);
            var sent = Drain();
            Assert.That(sent.count, Is.GreaterThan(3), "SDK шлёт пакеты по таймеру");
            Assert.That(sent.pitch, Is.EqualTo(-4f).Within(1e-4f), "тангаж инвертирован после проверки на капсуле");
            Assert.That(sent.roll, Is.EqualTo(2f).Within(1e-4f), "крен передаётся напрямую после проверки на капсуле");

            _go.SetActive(false);
            yield return Wait(0.1f);
            var last = Drain();
            Assert.That(last.count, Is.GreaterThan(0), "перед остановкой уходит пакет с нулями");
            Assert.That(last.pitch, Is.Zero);
            Assert.That(last.roll, Is.Zero);
        }
    }
}
