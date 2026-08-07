import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, of, throwError } from 'rxjs';
import { catchError, map, shareReplay, tap } from 'rxjs/operators';
import { Produit, CreateProduitDto, UpdateProduitDto } from '../models/produit.model';
import { environment } from '../../environments/environment';

@Injectable({
  providedIn: 'root'
})
export class ProduitService {
  private apiUrl = `${environment.apiUrl}/api/produits`;

  // Cache mémoire : partagé entre tous les composants, rejoue la dernière valeur
  // sans refaire de requête HTTP tant que le cache n'est pas invalidé
  private _cache$: Observable<Produit[]> | null = null;

  constructor(private http: HttpClient) {}

  getProduits(): Observable<Produit[]> {
    if (!this._cache$) {
      this._cache$ = this.http.get<Produit[]>(this.apiUrl).pipe(
        shareReplay(1),
        catchError(error => {
          this._cache$ = null; // vide le cache sur erreur pour forcer un nouvel essai
          return throwError(() => error);
        })
      );
    }
    return this._cache$;
  }

  private invalidate(): void {
    this._cache$ = null;
  }

  getProduit(id: number): Observable<Produit> {
    return this.http.get<Produit>(`${this.apiUrl}/${id}`).pipe(
      catchError(error => throwError(() => error))
    );
  }

  createProduit(dto: CreateProduitDto): Observable<Produit> {
    return this.http.post<Produit>(this.apiUrl, dto).pipe(
      tap(() => this.invalidate()),
      catchError(error => throwError(() => error))
    );
  }

  updateProduit(id: number, dto: UpdateProduitDto): Observable<Produit> {
    return this.http.put<Produit>(`${this.apiUrl}/${id}`, dto).pipe(
      tap(() => this.invalidate()),
      catchError(error => throwError(() => error))
    );
  }

  deleteProduit(id: number): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/${id}`).pipe(
      tap(() => this.invalidate()),
      catchError(error => throwError(() => error))
    );
  }

  getImageBlob(id: number): Observable<string> {
    return this.http.get(`${this.apiUrl}/${id}/image`, { responseType: 'blob' }).pipe(
      map(blob => URL.createObjectURL(blob)),
      catchError(() => of(''))
    );
  }

  uploadImage(id: number, file: File): Observable<{ objectKey: string; message: string }> {
    const fd = new FormData();
    fd.append('file', file);
    return this.http.post<{ objectKey: string; message: string }>(`${this.apiUrl}/${id}/image`, fd).pipe(
      tap(() => this.invalidate()),
      catchError(error => throwError(() => error))
    );
  }
}
