using System;
using HollowBelow.Core.Logging;
using UnityEngine;

namespace HollowBelow.Core.Engine
{
    /// <summary>Forwards <see cref="Log"/> output to the Unity console / player log.</summary>
    public sealed class UnityLogSink : ILogSink
    {
        public void Write(LogLevel level, string channel, string message, Exception exception)
        {
            string text = "[" + channel + "] " + message;
            switch (level)
            {
                case LogLevel.Warning:
                    Debug.LogWarning(text);
                    break;
                case LogLevel.Error:
                    if (exception != null)
                    {
                        Debug.LogError(text);
                        Debug.LogException(exception);
                    }
                    else
                    {
                        Debug.LogError(text);
                    }

                    break;
                default:
                    Debug.Log(text);
                    break;
            }
        }
    }
}
