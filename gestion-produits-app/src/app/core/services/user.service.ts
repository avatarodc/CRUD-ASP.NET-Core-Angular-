import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { DashboardStats, PagedResult, User } from '../../shared/models/user.model';
import { environment } from '../../../environments/environment';

@Injectable({ providedIn: 'root' })
export class UserService {
  private readonly API = `${environment.apiUrl}/api/users`;

  constructor(private http: HttpClient) {}

  getMe() { return this.http.get<User>(`${this.API}/me`); }

  updateMe(data: { firstName: string; lastName: string }) {
    return this.http.put<User>(`${this.API}/me`, data);
  }

  changePassword(currentPassword: string, newPassword: string) {
    return this.http.put(`${this.API}/me/password`, { currentPassword, newPassword });
  }

  getAll(page = 1, pageSize = 10, search = '', role = '') {
    const params = new HttpParams()
      .set('page', page)
      .set('pageSize', pageSize)
      .set('search', search)
      .set('role', role);
    return this.http.get<PagedResult<User>>(this.API, { params });
  }

  create(data: { firstName: string; lastName: string; email: string; password: string; role: string }) {
    return this.http.post<User>(this.API, data);
  }

  update(id: string, data: { firstName: string; lastName: string; role: string }) {
    return this.http.put<User>(`${this.API}/${id}`, data);
  }

  toggleActive(id: string) {
    return this.http.patch<User>(`${this.API}/${id}/toggle-active`, {});
  }

  delete(id: string) {
    return this.http.delete(`${this.API}/${id}`);
  }

  getStats() {
    return this.http.get<DashboardStats>(`${this.API}/stats`);
  }
}
