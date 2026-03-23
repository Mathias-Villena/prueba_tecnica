namespace PRUEBA.Models
{
    public class Usuario
    {
        public int Id { get; set; }
        public string DNI { get; set; }
        public string Contrasena { get; set; }
        public string Nombres { get; set; }
        public string PrimerApellido { get; set; }
        public string SegundoApellido { get; set; }
        public bool Estado { get; set; }
        public int IntentosFallidos { get; set; }
        public DateTime? FechaBloqueo { get; set; }
    }

    public class LoginViewModel
    {
        public string Usuario { get; set; }
        public string Contrasena { get; set; }
        public string TipoDocumento { get; set; }
    }
}