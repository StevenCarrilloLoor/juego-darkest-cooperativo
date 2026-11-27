// Lanzador de un clic: ¿esta ya abierta la App con esos datos? (C# 5, .NET Framework 4.8). [20-oct-2026, defecto M de su revision]
// La App (src\DDCoop.App.Logica\InstanciaUnica.cs) toma un cerrojo con nombre por carpeta de datos y deja en una ficha con nombre
// (memoria compartida, sin fichero en disco) su pid y su ventana. Aqui se miran con los MISMOS nombres (Logica.CerrojoDeLaApp,
// FichaDeLaApp y AvisoDeLaApp) para no abrir una segunda App: si ya esta, se pone delante y se le pide que se restaure.
using System;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Threading;

namespace DDCoop.Lanzador
{
    internal sealed class AppAbierta
    {
        private const int Marca = 0x50434444;   // «DDCP»: InstanciaUnica.MarcaDeLaFicha
        private const int Version = 1;
        private const int Tamano = 32;

        public int Pid;
        public IntPtr Ventana;

        /// <summary>¿Hay una App viva con esa carpeta de datos? Mira su cerrojo sin quedarselo (si esta libre lo toma y lo suelta en
        /// el acto, en este mismo hilo).</summary>
        public static bool EstaAbierta(string carpetaDeDatos)
        {
            Mutex m;
            if (!Mutex.TryOpenExisting(Logica.CerrojoDeLaApp(carpetaDeDatos), out m)) return false;
            using (m)
            {
                try
                {
                    if (!m.WaitOne(0)) return true;
                }
                catch (AbandonedMutexException)
                {
                    // la App murio sin soltarlo: ahora es nuestro y se suelta abajo
                }

                m.ReleaseMutex();
                return false;
            }
        }

        /// <summary>Lo que dice la ficha de la App abierta con esos datos, o null si no hay ficha valida.</summary>
        public static AppAbierta Leer(string carpetaDeDatos)
        {
            try
            {
                using (var f = MemoryMappedFile.OpenExisting(Logica.FichaDeLaApp(carpetaDeDatos), MemoryMappedFileRights.Read))
                using (var v = f.CreateViewAccessor(0, Tamano, MemoryMappedFileAccess.Read))
                {
                    if (v.ReadInt32(0) != Marca || v.ReadInt32(4) != Version) return null;
                    var a = new AppAbierta();
                    a.Pid = (int)v.ReadInt64(8);
                    a.Ventana = new IntPtr(v.ReadInt64(16));
                    return a;
                }
            }
            catch (Exception ex)
            {
                if (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException) return null;
                throw;
            }
        }

        /// <summary>Espera hasta <paramref name="plazo"/> a que la ficha tenga ventana (la App puede estar aun abriendose).</summary>
        public static AppAbierta Esperar(string carpetaDeDatos, TimeSpan plazo)
        {
            var reloj = Stopwatch.StartNew();
            while (true)
            {
                var a = Leer(carpetaDeDatos);
                if ((a != null && a.Ventana != IntPtr.Zero) || reloj.Elapsed >= plazo) return a;
                Thread.Sleep(100);
            }
        }

        /// <summary>Le pide a la App que se vea (se restaura si estaba minimizada; con --fuera-de-pantalla solo lo apunta).</summary>
        public static bool PedirQueSeVea(string carpetaDeDatos)
        {
            EventWaitHandle aviso;
            if (!EventWaitHandle.TryOpenExisting(Logica.AvisoDeLaApp(carpetaDeDatos), out aviso)) return false;
            using (aviso) return aviso.Set();
        }

        /// <summary>La pone delante: el lanzador lo acaba de abrir la persona y tiene permiso de Windows para cambiar la ventana de
        /// delante; ademas se lo da a la App (para que se restaure ella). Nunca con --fuera-de-pantalla.</summary>
        public static void PonerDelante(AppAbierta a)
        {
            if (a == null) return;
            if (a.Pid > 0) Nativo.AllowSetForegroundWindow(a.Pid);
            if (a.Ventana == IntPtr.Zero || !Nativo.IsWindow(a.Ventana)) return;
            if (Nativo.IsIconic(a.Ventana)) Nativo.ShowWindow(a.Ventana, 9 /* SW_RESTORE */);
            Nativo.SetForegroundWindow(a.Ventana);
        }
    }
}
