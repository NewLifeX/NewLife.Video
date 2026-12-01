using System;
using NewLife.Video.FMp4.Interfaces;
using NewLife.Video.FMp4.MessagePack;

namespace NewLife.Video.FMp4;
    /// <summary>mfro</summary>
    public class MovieFragmentRandomAccessOffsetBox : FullBox, IFmp4MessagePackFormatter
    {
        /// <summary>mfro</summary>
        /// <param name="version"></param>
        /// <param name="flags"></param>
        public MovieFragmentRandomAccessOffsetBox(Byte version, UInt32 flags = 0) : base("mfro", version, flags) { }

        /// <summary>mfra 盒子大小</summary>
        public UInt32 MfraSize { get; set; }

        /// <summary>将当前对象序列化到缓冲区</summary>
        /// <param name="writer">目标写入器</param>
        public void ToBuffer(ref Fmp4MessagePackWriter writer)
        {
            Start(ref writer);

            WriterFullBoxToBuffer(ref writer);
            if (MfraSize > 0)
            {
                //人工
                writer.WriteUInt32(MfraSize);
            }
            else
            {
                //程序自动计算
                writer.CreateMfraSizePosition();
                writer.Skip(4, out _);
            }

            End(ref writer);
        }
    }