using BenchmarkDotNet.Running;

// 用法（必须 Release）：
//   dotnet run -c Release --project Benchmark/NewLife.Video.Benchmark -- --filter *Pixel*
//   dotnet run -c Release --project Benchmark/NewLife.Video.Benchmark -- --job short
BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
