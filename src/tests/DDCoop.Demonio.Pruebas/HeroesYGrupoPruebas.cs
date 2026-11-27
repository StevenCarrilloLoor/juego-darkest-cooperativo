namespace DDCoop.Demonio.Pruebas;

/// <summary>
/// [H5b] La orden «heroes» del demonio: la linea HEROES sigue igual (la lee el modo manual con
/// <c>^EVT HEROES lista="(.*)"$</c>) y detras va una linea GRUPO con quien va en la expedicion, por rango, sacado de la
/// partida (<c>raid/party/heroes</c>). La App la usa para no repartir el plantel entero del pueblo.
/// </summary>
public class HeroesYGrupoPruebas
{
    private static string Perfil(string nombre) =>
        Path.Combine(DatosDePruebas.Carpeta(typeof(HeroesYGrupoPruebas).Assembly), "perfiles", nombre);

    [Fact]
    public void La_linea_HEROES_no_cambia_de_forma()
    {
        var l = Programa.LineaDeHeroes(new SortedDictionary<int, (string, string)> { [1] = ("Reynauld", "crusader"), [7] = ("Para;celsus \"el\"", "plague_doctor") });
        Assert.Equal("lista=\"1:crusader:Reynauld;7:plague_doctor:Para,celsus 'el'\"", l);
        Assert.Matches("^lista=\"(.*)\"$", l);
    }

    [Fact]
    public void La_linea_GRUPO_lleva_el_grupo_de_la_partida_por_rango()
    {
        var grupo = PartidaEnDisco.Mapa(Perfil("ruinas-media-entrada"))!.Incursion.Grupo;
        Assert.Equal("heroes=1,2,7,8", Programa.LineaDeGrupo(grupo));
        Assert.Equal("heroes=8,2,1,7", Programa.LineaDeGrupo([8, 2, 1, 7]));
        Assert.Null(PartidaEnDisco.Mapa(Perfil("pueblo-semana1")));            // en el pueblo no hay incursion: sin linea GRUPO
    }
}
