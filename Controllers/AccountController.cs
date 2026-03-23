using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PRUEBA.Models;

namespace PRUEBA.Controllers
{
    public class AccountController : Controller
    {
        private readonly string _connectionString;

        public AccountController(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection");
        }

        // GET: Bienvenida (primera pantalla)
        public IActionResult Bienvenida()
        {
            return View();
        }

        // GET: Login
        public IActionResult Login()
        {
            if (TempData["SessionExpired"] != null)
                ViewBag.SessionExpired = true;
            return View();
        }

        // POST: Login
        [HttpPost]
        public IActionResult Login(LoginViewModel model)
        {
            using var conn = new SqlConnection(_connectionString);
            conn.Open();

            var cmd = new SqlCommand("SELECT * FROM Usuarios WHERE DNI = @dni", conn);
            cmd.Parameters.AddWithValue("@dni", model.Usuario);

            var reader = cmd.ExecuteReader();
            if (!reader.Read())
            {
                ViewBag.Error = "Usuario no encontrado.";
                return View(model);
            }

            var usuario = new Usuario
            {
                Id = (int)reader["Id"],
                DNI = reader["DNI"].ToString(),
                Contrasena = reader["Contrasena"].ToString(),
                Nombres = reader["Nombres"].ToString(),
                PrimerApellido = reader["PrimerApellido"].ToString(),
                SegundoApellido = reader["SegundoApellido"].ToString(),
                Estado = (bool)reader["Estado"],
                IntentosFallidos = (int)reader["IntentosFallidos"],
                FechaBloqueo = reader["FechaBloqueo"] as DateTime?
            };
            reader.Close();

            // Cuenta bloqueada permanentemente
            if (!usuario.Estado)
            {
                ViewBag.Error = "Su cuenta está bloqueada. Contacte al administrador.";
                return View(model);
            }

            // Bloqueo temporal (10 minutos)
            if (usuario.FechaBloqueo.HasValue)
            {
                var tiempoBloqueo = DateTime.Now - usuario.FechaBloqueo.Value;
                if (tiempoBloqueo.TotalMinutes < 10)
                {
                    return View("CuentaBloqueada");
                }
                else
                {
                    var cmdDesbloquear = new SqlCommand(
                        "UPDATE Usuarios SET IntentosFallidos = 0, FechaBloqueo = NULL WHERE Id = @id", conn);
                    cmdDesbloquear.Parameters.AddWithValue("@id", usuario.Id);
                    cmdDesbloquear.ExecuteNonQuery();
                    usuario.IntentosFallidos = 0;
                    usuario.FechaBloqueo = null;
                }
            }

            // Contraseña incorrecta
            if (usuario.Contrasena != model.Contrasena)
            {
                int intentos = usuario.IntentosFallidos + 1;

                if (intentos >= 5)
                {
                    var cmdBloquear = new SqlCommand(
                        "UPDATE Usuarios SET IntentosFallidos = @intentos, FechaBloqueo = @fecha WHERE Id = @id", conn);
                    cmdBloquear.Parameters.AddWithValue("@intentos", intentos);
                    cmdBloquear.Parameters.AddWithValue("@fecha", DateTime.Now);
                    cmdBloquear.Parameters.AddWithValue("@id", usuario.Id);
                    cmdBloquear.ExecuteNonQuery();
                    return View("CuentaBloqueada");
                }
                else
                {
                    var cmdIntentos = new SqlCommand(
                        "UPDATE Usuarios SET IntentosFallidos = @intentos WHERE Id = @id", conn);
                    cmdIntentos.Parameters.AddWithValue("@intentos", intentos);
                    cmdIntentos.Parameters.AddWithValue("@id", usuario.Id);
                    cmdIntentos.ExecuteNonQuery();

                    ViewBag.Error = $"Contraseña incorrecta. Intento {intentos} de 5.";
                    return View(model);
                }
            }

            // Login exitoso — resetear intentos
            var cmdReset = new SqlCommand(
                "UPDATE Usuarios SET IntentosFallidos = 0, FechaBloqueo = NULL WHERE Id = @id", conn);
            cmdReset.Parameters.AddWithValue("@id", usuario.Id);
            cmdReset.ExecuteNonQuery();

            // Guardar sesión
            HttpContext.Session.SetString("UsuarioNombre", $"{usuario.Nombres} {usuario.PrimerApellido}");
            HttpContext.Session.SetString("UsuarioDNI", usuario.DNI);
            HttpContext.Session.SetInt32("UsuarioId", usuario.Id);
            HttpContext.Session.SetString("UltimaActividad", DateTime.Now.ToString());

            return RedirectToAction("Perfil");
        }

        // GET: Perfil
        public IActionResult Perfil()
        {
            var usuarioId = HttpContext.Session.GetInt32("UsuarioId");
            if (usuarioId == null)
                return RedirectToAction("Login");

            // Verificar inactividad (20 minutos)
            var ultimaActividad = HttpContext.Session.GetString("UltimaActividad");
            if (ultimaActividad != null)
            {
                var ultima = DateTime.Parse(ultimaActividad);
                if ((DateTime.Now - ultima).TotalMinutes >= 20)
                {
                    HttpContext.Session.Clear();
                    TempData["SessionExpired"] = true;
                    return RedirectToAction("Login");
                }
            }

            HttpContext.Session.SetString("UltimaActividad", DateTime.Now.ToString());

            using var conn = new SqlConnection(_connectionString);
            conn.Open();
            var cmd = new SqlCommand("SELECT * FROM Usuarios WHERE Id = @id", conn);
            cmd.Parameters.AddWithValue("@id", usuarioId);
            var reader = cmd.ExecuteReader();
            reader.Read();

            var usuario = new Usuario
            {
                Nombres = reader["Nombres"].ToString(),
                PrimerApellido = reader["PrimerApellido"].ToString(),
                SegundoApellido = reader["SegundoApellido"].ToString(),
                DNI = reader["DNI"].ToString(),
            };

            return View(usuario);
        }

        // Cerrar sesión
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Login");
        }

        // Extender sesión (AJAX)
        [HttpPost]
        public IActionResult ExtenderSesion()
        {
            HttpContext.Session.SetString("UltimaActividad", DateTime.Now.ToString());
            return Json(new { success = true });
        }
    }
}