SELECT DISTINCT LTRIM(RTRIM(prov_clave)) AS prov_clave,
       LTRIM(RTRIM(prov_nombre)) AS prov_nombre
FROM vwProveedor
WHERE prov_clave IN (
    SELECT prov_clave FROM tb_mstr_recepcion_mp WHERE rmp_fecha >= DATEADD(DAY, -365, GETDATE())
    UNION
    SELECT prov_clave FROM tb_mstr_recepcion_pt WHERE rpt_fecha >= DATEADD(DAY, -365, GETDATE())
    UNION
    SELECT prov_clave FROM tb_mstr_recepcion_esparrago WHERE rmp_fecha >= DATEADD(DAY, -365, GETDATE())
)
ORDER BY LTRIM(RTRIM(prov_nombre)) ASC;