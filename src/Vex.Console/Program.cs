using System;
using System.Text;
using CodeWF.Toolkit.Logging;
using Vex.Cli;

Console.OutputEncoding = new UTF8Encoding(false);
Logger.Initialize(new LoggerOptions { EnableConsole = false });
return Commands.Run(args);
